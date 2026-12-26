using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using System.Linq;
partial class Viewer {
 static readonly string cacheDir=Path.Combine(Root,"缩略图缓存");
 static readonly object gate=new object();
 static readonly Dictionary<string,Task<BitmapSource>> cache=new Dictionary<string,Task<BitmapSource>>();
 static readonly Queue<string> fifo=new Queue<string>();
 static readonly SemaphoreSlim slots=new SemaphoreSlim(4);
 static string FileFor(string path,string stamp){
  using(var hash=System.Security.Cryptography.SHA256.Create())return Path.Combine(cacheDir,BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(path+"|"+stamp))).Replace("-","")+".jpg");
 }
 static readonly object[] locks=Enumerable.Range(0,64).Select(i=>new object()).ToArray();
 static object FileLock(string path){return locks[path.GetHashCode()&63];}
 static BitmapSource Decode(string path,string stamp){
  lock(FileLock(path)){
   var file=FileFor(path,stamp);
   if(File.Exists(file)){var cached=ReadPic(file,0);if(cached!=null)return cached;}
   var pic=ReadPic(path,320);if(pic==null)return null;
   var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    Directory.CreateDirectory(cacheDir);var encoder=new JpegBitmapEncoder{QualityLevel=88};encoder.Frames.Add(BitmapFrame.Create(pic));
    using(var fs=File.Create(tmp))encoder.Save(fs);
    if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
   }catch{try{File.Delete(tmp);}catch{}}
   return pic;
  }
 }
 CancellationTokenSource warming=new CancellationTokenSource();
 TextBlock warmLabel;ProgressBar warmBar;int doneCount,totalCount,failedCount;
 void AttachProgress(){
  warmLabel=T("",11.5,muted);warmLabel.TextWrapping=System.Windows.TextWrapping.Wrap;warmLabel.Margin=new System.Windows.Thickness(8,2,8,4);
  warmBar=new ProgressBar{Height=5,Margin=new System.Windows.Thickness(8,0,8,8)};
  side.Children.Add(warmLabel);side.Children.Add(warmBar);ShowProgress();
 }
 void ShowProgress(){
  warmBar.Maximum=Math.Max(1,totalCount);warmBar.Value=doneCount;
  warmLabel.Text=totalCount==0?"暂无缩略图":(doneCount<totalCount?"正在缓存 ":failedCount>0?"已处理 ":"缓存完成 ")+doneCount+" / "+totalCount+(failedCount==0?"":"\n失败 "+failedCount+" 张，重新扫描可重试");
 }
 static bool Prepare(string path,string stamp){
  try{var f=new FileInfo(FileFor(path,stamp));if(f.Exists&&f.Length>0)return true;
   if(Decode(path,stamp)==null)return false;f.Refresh();return f.Exists&&f.Length>0;
  }catch{return false;}
 }
 Task warmJob;
 void StartWarm(){
  warming.Cancel();warming.Dispose();warming=new CancellationTokenSource();var token=warming.Token;
  var all=s.Books.OrderByDescending(b=>s.Current>=0&&b==s.Books[s.Current]).SelectMany(b=>b.Rows).ToArray();
  var covers=list.Skip(page*size).Take(size).SelectMany(p=>p.Images.Take(1));
  var paths=covers.Concat(all.SelectMany(p=>p.Images.Take(1)))
      .Concat(all.SelectMany(p=>p.Images.Skip(1))).Distinct(StringComparer.OrdinalIgnoreCase)
      .Select(path=>new KeyValuePair<string,string>(path,Importer.Stamps[path])).ToArray();
  doneCount=failedCount=0;totalCount=paths.Length;ShowProgress();
  Action<Tuple<int,int>> report=v=>Dispatcher.BeginInvoke(new Action(()=>{if(!token.IsCancellationRequested&&v.Item1>=doneCount){doneCount=v.Item1;failedCount=v.Item2;ShowProgress();}}));
  bool complete=s.Books.All(b=>b.Rows.Count>0 && !b.Status.Contains("离线") && !b.Status.Contains("读取失败"));
  warmJob=Task.Run(()=>{
      WarmAll(paths,token,report);
      if(complete && !token.IsCancellationRequested) TrimUnused(paths,token);
  });
 }
 // 只回收未引用且符合本程序缓存命名的文件；不访问表格及原始素材。
 static void TrimUnused(KeyValuePair<string,string>[] paths,CancellationToken token) {
  if(paths.Length==0 || !Directory.Exists(cacheDir))return;
  try {
   var active=new HashSet<string>(paths.Select(p=>FileFor(p.Key,p.Value)),StringComparer.OrdinalIgnoreCase);
   var files=new DirectoryInfo(cacheDir).GetFiles("*.jpg")
       .Where(f=>System.Text.RegularExpressions.Regex.IsMatch(f.Name,@"^[A-F0-9]{64}\.jpg$") &&
           (f.Attributes & FileAttributes.ReparsePoint)==0).ToArray();
   long total=files.Sum(f=>f.Length);
   const long limit=512L*1024*1024;
   foreach(var file in files.Where(f=>!active.Contains(f.FullName)).OrderBy(f=>f.LastWriteTimeUtc)){
    if(token.IsCancellationRequested)return;
    if(total<=limit && file.LastWriteTimeUtc>DateTime.UtcNow.AddDays(-30))break;
    if(file.LastWriteTimeUtc>DateTime.UtcNow.AddDays(-1))continue;
    long length=file.Length;
    file.Delete();
    total-=length;
   }
  } catch(IOException) { } catch(UnauthorizedAccessException) { }
 }
 static void WarmAll(KeyValuePair<string,string>[] paths,CancellationToken token,Action<Tuple<int,int>> report){
  int done=0,failed=0;var sync=new object();var timer=Stopwatch.StartNew();
  Parallel.ForEach(paths,new ParallelOptions{MaxDegreeOfParallelism=2},(pair,loop)=>{
   if(token.IsCancellationRequested){loop.Stop();return;}
   bool ok=Prepare(pair.Key,pair.Value);
   lock(sync){done++;if(!ok)failed++;if(done==paths.Length||timer.ElapsedMilliseconds>=100){report(Tuple.Create(done,failed));timer.Restart();}}
  });
 }
 static async Task<BitmapSource> Fetch(string path,string stamp) {
  await slots.WaitAsync().ConfigureAwait(false);
  try {return await Task.Run(()=>Decode(path,stamp)).ConfigureAwait(false);}
  finally {slots.Release();}
 }
 static Task<BitmapSource> RequestPic(string path) {
  string stamp;
  Importer.Stamps.TryGetValue(path,out stamp);
  string key=path+"|"+stamp;
  lock(gate) {
   Task<BitmapSource> job;
   if(cache.TryGetValue(key,out job)) {
    if(!job.IsCompleted || (job.Status==TaskStatus.RanToCompletion && job.Result!=null))return job;
    cache.Remove(key);
   }
   while(fifo.Count>=160)cache.Remove(fifo.Dequeue());
   fifo.Enqueue(key);
   return cache[key]=Fetch(path,stamp);
  }
 }
 static async void FillImage(Image image,Task<BitmapSource> task){try{image.Source=await task;}catch{}}
 Image Thumb(string path,int h){var image=new Image{Stretch=Stretch.Uniform};if(h>0)image.Height=h;var task=RequestPic(path);if(task.Status==TaskStatus.RanToCompletion)image.Source=task.Result;else FillImage(image,task);return image;}
 int generation;
 async void Prefetch(){
  int id=++generation;
  var next=list.Skip((page+1)*size).Take(2*size)
     .Concat(list.Skip(Math.Max(0,(page-1)*size)).Take(size))
     .Where(p=>p.Images.Count>0).Select(p=>p.Images[0]).ToArray();
  try {
   for(int i=0;i<next.Length&&generation==id;i+=3)
    await Task.WhenAll(next.Skip(i).Take(3).Select(RequestPic));
  } catch(Exception ex){ Debug.WriteLine(ex.Message); }
 }
}
