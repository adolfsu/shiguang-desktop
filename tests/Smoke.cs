using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
partial class Viewer {
    static void LiveSmoke() {
        var sampleStore=store;
        store=Path.Combine(Root,"first-run.json");
        var fresh=TestWindow();
        Check(fresh.s.Books.Count==0 && fresh.s.Current==-1 && !File.Exists(store),"first run");
        Console.WriteLine("first run: empty library");
        store=sampleStore;
        interactive=true;
        try {
            var w=new Viewer{Left=-16000,Top=-16000,Opacity=0,ShowInTaskbar=false,ShowActivated=false,WindowState=WindowState.Normal};
            w.Show();w.UpdateLayout();
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
            int checks=0;
            timer.Tick+=(o,e)=>{if(++checks>400||(!w.scanning&&w.warmJob!=null)){timer.Stop();frame.Continue=false;}};
            timer.Start();Dispatcher.PushFrame(frame);
            Check(w.origin.Count==400&&w.warmJob!=null,"background load "+w.scanInfo);
            interactive=false;
            w.Smoke();
            w.Hide();
        } finally { interactive=false; }
    }
    void InspectModal(Action show,string name,int minRows) {
        bool ok=false;
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
            var child=OwnedWindows.Cast<Window>().FirstOrDefault();
            if(child==null) return;
            var body=child.Content as DockPanel;
            var table=body==null?null:body.Children.OfType<DataGrid>().FirstOrDefault();
            ok=child.Title.Contains(name)&&(minRows==0||table!=null&&table.Items.Count>=minRows && table.ActualHeight>100);
            child.Close();
        }));
        show();Check(ok,"modal "+name);
        Console.WriteLine("modal pass "+name);
    }
    void Smoke() {
        Switch(-1);
        Check(list.Count==400,"baseline");
        var a=s.Books[0];var b=s.Books[1];
        Check(SuggestCategory(a.Category+" 第2期")==a.Category && SuggestCategory("新类目")=="","category suggestion");
        var first=Importer.Read(a.Dir,a.File,"",CancellationToken.None,true);
        var second=Importer.Read(a.Dir,a.File,"",CancellationToken.None,true);
        Check(second.Rows.Count==200&&second.Reused>0&&first.Reused>0,"incremental");
        Console.WriteLine("incremental reused "+second.Reused);
        Check(!SameGroup(a,b),"cross");
        var p1=new Post{Id="1111111111111111111"};
        var p2=new Post{Id="2222222222222222222"};
        var p3=new Post{Id="1111111111111111111"};
        var p4=new Post{Id="3333333333333333333"};
        p1.Fields["排名"]="9";p2.Fields["排名"]="2";p3.Fields["排名"]="4";p4.Fields["排名"]="1";
        p1.Fields["作者账号"]=p3.Fields["作者账号"]="同一达人";
        p1.Fields["话题1"]=p3.Fields["话题1"]="同一话题";
        var x=new List<Post>{p1,p2};var y=new List<Post>{p3,p4};
        var works=Comparison(x,y,"作品","全部",false);
        Check(Comparison(x,y,"作品","新增",false).Rows.Count==1 && Comparison(x,y,"作品","退出",false).Rows.Count==1,"set difference");
        Check(works.Rows.Count==3&&works.Rows.Single(r=>r.Cells[1]=="连续入榜").Cells[4]=="5","compare");
        Check(Comparison(x,y,"达人","连续入榜",false).Rows.Single().Posts.Count==2,"creator");
        Check(Comparison(x,y,"话题","连续入榜",false).Rows.Single().Cells[3]=="1","topic");
        var actual=Comparison(TopRows(a,200),TopRows(b,200),"作品","全部",true);
        Check(actual.Rows.Count==400&&actual.Rows.Count(r=>r.Cells[1]=="共有")==0,"fixture comparison");
        rules["排名"]=Tuple.Create(-1.0,20.0,"~20");var saved=CurrentScope("top");
        s.Searches.Add(saved);rules.Clear();
        Check(RestoreScope(saved)&&FilterScope().Count==40,"saved filters");
        UpdateWork(list.Take(2).ToList(),"选品 选品","待测试");
        Check(WorkRows("选品","待测试",false,false).Rows.Count==2,"worklist");
        Check(WorkRows("选品","待测试",true,false).Rows.Sum(r=>r.Posts.Count)==2,"group");
        Check(Save()&&ParseState(File.ReadAllText(store)).Searches.Count==1,"roundtrip");
        Check(!MetricRange.Parse("不足500").Intersects(500,-1)&&MetricRange.Parse("1万以上").Intersects(20000,-1),"open bounds");
        Check(Num("1-2万")==10000&&Num("7,500-1万")==7500,"units");
        InspectModal(CompareBooks,"榜单对比",400);
        InspectModal(Workbench,"选题与复盘",2);
        InspectModal(ManageBooks,"榜单管理",0);
        InspectModal(TransferPanel,"跨设备迁移",0);
        InspectModal(About,"关于拾光",0);
        InspectModal(Presets,"筛选方案",0);
        Check(origin.Count==400,"origin index");
        var alpha=new Book{Name="一",Rows=x,Category="样本"};
        var beta=new Book{Name="二",Rows=y,Category="样本"};
        var gamma=new Book{Name="三",Rows=y,Category="样本"};
        var series=Trend(new[]{alpha,beta,gamma},20,"作品","");
        Check(series.Rows[0].Cells[2]=="3" && series.Rows.Count==3,"trend");
        var big=Enumerable.Range(0,10000).Select(i=>list[i%list.Count]).ToList();
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var largeMatrix=Compute(big,"观看次数","成交金额",1,0);
        Check(largeMatrix.Rows.Sum(r=>r.Drill.Values.Sum(v=>v.Count))==10000,"10k");
        Console.WriteLine("10000-record matrix ms="+watch.ElapsedMilliseconds);
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        rules.Clear();Navigate(4);dim="发布日期";axis="发布日期";BuildReport();FlushReport();
        Check(viewMode==2 && tableFrame.IsVisible,"large matrix fallback");
        LoadBook(a);Check(origin.Count==400,"reload");
        Console.WriteLine("SMOKE PASS");
    }
}
