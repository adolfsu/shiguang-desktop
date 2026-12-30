using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Viewer {
    void TransferPanel() {
        if(scanning)return;
        var body=new StackPanel{Margin=new Thickness(20),Width=510};
        var win=Popup("跨设备迁移与备份",body);
        body.Children.Add(T("把当前作品库带到另一台电脑",18,ink,true));
        body.Children.Add(Wrap("自动打包全部已登记榜单及其关联的图片、视频、封面、JSON 元数据，保留收藏、标签、笔记、复盘进度、筛选方案和主题。包含全部榜单，不受当前筛选影响。",muted));
        body.Children.Add(Wrap("新电脑安装拾光后，选择同一个迁移包即可恢复，路径会自动重建。缓存会在本机重新生成。",muted));
        body.Children.Add(Wrap("导入会替换当前作品库，导入前自动保留独立备份，原始榜单和素材不会删除。包内含原始数据及个人笔记，请妥善保管。",amber));
        body.Children.Add(Flow(B("导出迁移包",()=>{win.Close();TransferWorkspace(false);},true),
            B("导入迁移包",()=>{win.Close();TransferWorkspace(true);})) );
        win.ShowDialog();
    }
    void TransferWorkspace(bool importing) {
        if(scanning)return;
        string file;
        if(importing) {
            var picker=new Microsoft.Win32.OpenFileDialog{Filter="拾光迁移包|*.sgpack",Title="选择迁移包"};
            if(picker.ShowDialog(this)!=true)return;file=picker.FileName;
            if(MessageBox.Show("将用迁移包替换当前全部榜单和个人记录，并保留导入前备份。是否继续？","导入迁移包",
                MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        } else {
            var picker=new Microsoft.Win32.SaveFileDialog{Filter="拾光迁移包|*.sgpack",DefaultExt=".sgpack",FileName="拾光迁移-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".sgpack"};
            if(picker.ShowDialog(this)!=true)return;file=picker.FileName;
            if(!String.Equals(Path.GetExtension(file),".sgpack",StringComparison.OrdinalIgnoreCase)) {MessageBox.Show("请使用 .sgpack 作为迁移包扩展名。");return;}
        }
        if(!Save()||!BeginScan(importing?"正在导入迁移包…":"正在导出迁移包…"))return;
        transferring=true;warming.Cancel();Home();
        var body=new StackPanel{Margin=new Thickness(22),Width=440};
        var dialog=Popup(importing?"正在恢复作品库":"正在打包作品库",body);
        var status=Wrap("正在准备，请稍候…",ink);body.Children.Add(status);
        body.Children.Add(new ProgressBar{IsIndeterminate=true,Height=8,Margin=new Thickness(4,15,4,15)});
        body.Children.Add(B("取消",()=>scanToken.Cancel()));
        bool running=true;dialog.Closing+=(o,e)=>{if(running){scanToken.Cancel();e.Cancel=true;}};
        var watch=System.Diagnostics.Stopwatch.StartNew();
        Action<string> progress=value=>{if(watch.ElapsedMilliseconds<120)return;watch.Restart();
            Dispatcher.BeginInvoke(new Action(()=>status.Text=value));};
        var token=scanToken.Token;
        string destination=Path.Combine(Root,"迁移数据",Guid.NewGuid().ToString("N")),backup=null,error=null;
        bool committed=false;
        dialog.Loaded+=async (o,e)=>{
            try {
                if(importing) {
                    var next=await Task.Run(()=>WorkspaceTransfer.Import(file,destination,token,progress),token);
                    token.ThrowIfCancellationRequested();
                    backup=store+".迁移前-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".json";
                    File.Copy(store,backup,false);
                    var old=s;s=next;dirty=true;
                    if(!Save()){s=old;dirty=false;throw new IOException("恢复结果未能保存，当前作品库保持原状。");}
                    committed=true;
                    foreach(var book in s.Books)foreach(var post in book.Rows)foreach(var path in post.Images) {
                        var info=new FileInfo(path);Importer.Stamps[path]=info.LastWriteTimeUtc.Ticks+":"+info.Length;
                    }
                } else {
                    // UI 被锁定后再交给后台，避免序列化期间状态被修改。
                    await Task.Run(()=>WorkspaceTransfer.Export(s,file,token,progress),token);committed=true;
                }
            } catch(OperationCanceledException) {error="迁移已取消，当前作品库未改变。";}
              catch(Exception ex) {error=ex.Message;}
            finally {
                if(importing&&!committed&&Directory.Exists(destination)) {
                    try{Directory.Delete(destination,true);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
                running=false;dialog.Close();
            }
        };
        dialog.ShowDialog();
        transferring=false;
        EndScan(error==null?(importing?"已恢复迁移包":"已导出迁移包"):error);
        if(error!=null)MessageBox.Show(error,"迁移未完成");
        else MessageBox.Show(importing?"已恢复 "+s.Books.Count+" 份榜单及个人记录。\n导入前备份："+backup:
            "迁移包已保存：\n"+file+"\n在另一台电脑的拾光中选择「导入迁移包」即可恢复。","迁移完成");
    }
}
