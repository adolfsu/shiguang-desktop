using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Viewer
{
 void Benchmark(){
  warmJob.Wait();
  Show();UpdateLayout();
  Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{}));
  Console.WriteLine(warmLabel.Text);
  if(doneCount!=totalCount||failedCount!=0)throw new Exception("progress");
  var paths=s.Books.SelectMany(b=>b.Rows).SelectMany(p=>p.Images).Distinct().ToArray();
  var watch=Stopwatch.StartNew();
  int ok=0;
  foreach(var group in paths.Select((v,i)=>new{v,i}).GroupBy(x=>x.i/40)){
   var tasks=group.Select(x=>RequestPic(x.v)).ToArray();
   Task.WaitAll(tasks);
   ok+=tasks.Count(t=>t.Result!=null);
  }
  Console.WriteLine("prebuilt="+ok+"/"+paths.Length+" ms="+watch.ElapsedMilliseconds);
  if(ok!=paths.Length)throw new Exception("unreadable thumbnail");
  var first=list.Where(p=>p.Images.Count>0).Take(20).Select(p=>p.Images[0]).ToArray();
  Task.WaitAll(first.Select(RequestPic).ToArray());
  var times=new List<double>();
  for(int i=0;i<1000;i++){
   watch.Restart();
   foreach(var path in first)if(RequestPic(path).Result==null)throw new Exception("missing");
   watch.Stop();times.Add(watch.Elapsed.TotalMilliseconds);
  }
  times.Sort();
  Console.WriteLine("20 cached lookups ms median="+times[500]+" p99="+times[990]+" max="+times[999]);
  UpdateLayout();
  var portrait=(Grid)((Border)((StackPanel)((Border)cards.Children[0]).Child).Children[0]).Child;
  Console.WriteLine("portrait="+portrait.ActualWidth+"x"+portrait.ActualHeight);
  if(portrait.ActualHeight<=portrait.ActualWidth)throw new Exception("layout");
  Hide();
 }

    void Test()
    {
        Switch(-1);
        foreach (var b in s.Books) Console.WriteLine(b.Name + " " + b.Rows.Count + " matched=" + b.Rows.Count(Has) + " video=" + b.Rows.Count(Video));
        if (list.Count != 400 || list.Count(Has) != 400) throw new Exception("match");
        Show();
        UpdateLayout();
        Console.WriteLine("grid=" + cards.ItemWidth + " count=" + cards.Children.Count);
        Detail(list.FindIndex(p => !Video(p) && p.Images.Count > 1));
        UpdateLayout();
        Photo(1);
        UpdateLayout();
        if (large.Source == null) throw new Exception("image");
        Console.WriteLine("image=" + large.ActualWidth + "x" + large.ActualHeight);
        Back();
        type.SelectedIndex = 2;
        if (list.Count != 183) throw new Exception("video");
        // 视频文件仅为类型识别用的占位数据，保存测试在真实可解码的图片上进行。
        type.SelectedIndex = 1;
        Detail(0);
        UpdateLayout();
        tags.Text = "测试";
        note.Text = "分析笔记";
        M(active).Star = true;
        Save();
        var saved = json.Deserialize<State>(File.ReadAllText(store));
        if (saved.Marks[active.Id].Note != note.Text || !saved.Marks[active.Id].Star || saved.Books.Count != 2) throw new Exception("save");
        Console.WriteLine("saved ok");
        Back();
        var fake = new Post();
        s.Books[0].Rows.Add(fake);
        origin[fake] = s.Books[0];
        type.SelectedIndex = 3;
        if (list.Count != 1) throw new Exception("missing");
        Detail(0);
        Back();
        s.Books[0].Rows.Remove(fake);
        type.SelectedIndex = 0;
        query.Text = "示例作者 01";
        if (list.Count == 0 || list.Count == 400) throw new Exception("search");
        lo.Text = "2.5万";
        order.SelectedIndex = 1;
        Console.WriteLine("filter=" + list.Count);
        s.Dark = true;
        Switch(0);
        UpdateLayout();
        Console.WriteLine("OK");
        saveTimer.Stop();
        Hide();
        File.Delete(store);
        File.Delete(store + ".bak");
    }
}
