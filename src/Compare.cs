using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

partial class Viewer {
    static bool SameGroup(Book a,Book b) {
        return !String.IsNullOrWhiteSpace(a.Category)&&String.Equals(a.Category,b.Category,StringComparison.OrdinalIgnoreCase);
    }
    static string CompareSummary(Book a,Book b) {
        bool overlap=a.From!=""&&b.From!=""&&a.To!=""&&b.To!=""&& !new[]{a.From,b.From,a.To,b.To}.Any(String.IsNullOrWhiteSpace);
        string dates=overlap?(String.CompareOrdinal(a.To,b.From)>=0&&String.CompareOrdinal(b.To,a.From)>=0?
            "统计周期重叠，部分作品可能重复出现。":"统计周期未重叠。"):"周期信息不完整，无法判断重叠。";
        if(overlap&&String.CompareOrdinal(a.From,b.From)>0)dates+=" A 的开始时间更晚，建议交换顺序。";
        return (SameGroup(a,b)?"同类目对比 · "+a.Category+"。":"跨类目或类目未标注，仅比较样本，不能推断增长。")+dates;
    }
    static int Ranking(Post p) {
        int rank;
        return Int32.TryParse(p.Get("排名"),out rank)&&rank>0?rank:Int32.MaxValue;
    }
    List<Post> TopRows(Book book,int n) {
        return book.Rows.Where(p=>Ranking(p)<=n).OrderBy(Ranking).GroupBy(MarkKey).Select(g=>g.First()).ToList();
    }
    string[] CompareKeys(Post p,string mode) {
        if(mode=="话题")return Topics(p);
        if(mode=="达人")return Author(p)==""?new string[0]:new[]{(p.Get("作者账号")==""?"昵称 · ":"账号 · ")+Author(p)};
        return String.IsNullOrEmpty(p.Id)?new string[0]:new[]{p.Id};
    }
    static string RateDelta(int a,int totalA,int b,int totalB) {
        if(totalA==0||totalB==0)return "—";
        return (100.0*b/totalB-100.0*a/totalA).ToString("+0.0;-0.0;0.0",StatCulture)+" 个百分点";
    }
    Result Comparison(List<Post> a,List<Post> b,string dimension,string filter,bool cross) {
        bool works=dimension=="作品";
        var result=new Result{Headers=works?
            new[]{"作品 ID","入榜情况","上期名次","本期名次","名次提升","达人","作品文案"}:
            new[]{dimension,"入榜情况","上期次数","本期次数","上期覆盖率","本期覆盖率","覆盖率差值","达人昵称"}};
        if(dimension=="话题")result.Headers=result.Headers.Take(7).ToArray();
        Func<List<Post>,ILookup<string,Post>> groups=rows=>rows.SelectMany(p=>CompareKeys(p,dimension),
            (p,key)=>new{p,key}).ToLookup(x=>x.key,x=>x.p,StringComparer.Ordinal);
        var left=groups(a);var right=groups(b);
        foreach(var key in left.Select(g=>g.Key).Union(right.Select(g=>g.Key))) {
            var x=left[key].ToList();var y=right[key].ToList();
            string status=x.Count==0?(cross?"仅 B":"新增"):y.Count==0?(cross?"仅 A":"退出"):(cross?"共有":"连续入榜");
            if(filter!="全部" && status!=filter)continue;
            var posts=x.Concat(y).ToList();
            string[] values;
            if(works) values=new[]{key,status,x.Count==0?"—":x[0].Get("排名"),y.Count==0?"—":y[0].Get("排名"),
                x.Count>0&&y.Count>0?(Ranking(x[0])-Ranking(y[0])).ToString():"—",
                posts.Last().Get("作者昵称"),Caption(posts.Last())};
            else {
                values=new[]{key,status,x.Count.ToString(),y.Count.ToString(),Percent(x.Count,a.Count),Percent(y.Count,b.Count),
                    RateDelta(x.Count,a.Count,y.Count,b.Count),posts.Last().Get("作者昵称")};
                if(dimension=="话题")values=values.Take(7).ToArray();
            }
            result.Rows.Add(new Record{Cells=values,Posts=posts});
        }
        if(cross){
            result.Headers=result.Headers.Select(h=>h.Replace("上期","A ").Replace("本期","B ").Replace("名次提升","名次差 A−B")).ToArray();
        }
        result.Rows=works?result.Rows.OrderBy(r=>Num(r.Cells[3])<0?Double.MaxValue:Num(r.Cells[3])).ToList():
            result.Rows.OrderByDescending(r=>Num(r.Cells[3])).ThenByDescending(r=>Num(r.Cells[2])).ToList();
        return result;
    }
    Result Trend(IList<Book> series,int n,string dimension,string search) {
        var snapshots=series.Select(b=>TopRows(b,n)).ToList();
        var sets=snapshots.Select(items=>items.SelectMany(p=>CompareKeys(p,dimension),
            (post,key)=>new{post,key}).ToLookup(pair=>pair.key,pair=>pair.post)).ToList();
        var result=new Result{Headers=new[]{dimension,"入榜期数","连续期数"}.Concat(series.Select(b=>b.Name)).ToArray()};
        foreach(var key in sets.SelectMany(lookup=>lookup.Select(g=>g.Key)).Distinct()){
            if(search!="" && key.IndexOf(search,StringComparison.OrdinalIgnoreCase)<0)continue;
            var posts=sets.Select(lookup=>lookup[key].ToList()).ToList();
            int streak=posts.AsEnumerable().Reverse().TakeWhile(g=>g.Count>0).Count();
            var cells=new[]{key,posts.Count(g=>g.Count>0).ToString(),streak.ToString()}.Concat(posts.Select((g,i)=>
                dimension=="作品"?(g.Count==0?"—":g[0].Get("排名")):
                g.Count+" · "+Percent(g.Count,snapshots[i].Count))).ToArray();
            result.Rows.Add(new Record{Cells=cells,Posts=posts.SelectMany(g=>g).ToList()});
        }
        result.Rows=result.Rows.OrderByDescending(r=>Int32.Parse(r.Cells[1]))
            .ThenByDescending(r=>Int32.Parse(r.Cells[2])).ThenByDescending(r=>r.Posts.Count).ToList();
        return result;
    }
    void CompareBooks() {
        if(scanning)return;
        if(s.Books.Count<2){MessageBox.Show("请先导入两份榜单。同类目不同时期请用不同文件名保留快照。");return;}
        var root=new DockPanel{Margin=new Thickness(18)};
        var win=ToolPanel("榜单对比 · 作品、达人与话题",root);
        var names=s.Books.Select((v,i)=>(i+1)+" · "+v.Name).ToArray();
        var hint=Wrap("",muted);
        var summaryLine=Wrap("",link);
        var table=ToolGrid();
        string mode="作品",filter="全部";
        var top=Input("前 N 名",84);top.Text="200";
        var search=Input("搜索比较结果",172);

        Result current=null;List<string[]> notes=null;
        int ai=0,bi=1;
        bool updating=false;
        var multi=new CheckBox{Content="同类目多期",Foreground=ink,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8)};
        Action refresh=null;
        ComboBox rightPickForTrend=null;
        var status=new ComboBox{MinWidth=115,Margin=new Thickness(3)};
        refresh=()=>{
            if(updating)return;
            int n;
            var a=s.Books[ai];var b=s.Books[bi];
            current=null;table.ItemsSource=null;summaryLine.Text="";
            status.IsEnabled=multi.IsChecked!=true;
            if(rightPickForTrend!=null)rightPickForTrend.IsEnabled=multi.IsChecked!=true;
            if((ai==bi&&multi.IsChecked!=true)||!Int32.TryParse(top.Text,out n)||n<=0){hint.Text="请选两份不同的榜单，并填写有效的正整数名次。";return;}
            if(multi.IsChecked==true){
                var series=s.Books.Where(book=>SameGroup(a,book)).OrderBy(book=>String.IsNullOrEmpty(book.To)?book.Captured:book.To).ToList();
                if(series.Count<2) {hint.Text="A 榜所在类目还需要另一份榜单。请在榜单管理中核对类目并登记新一期。";return;}
                if(series.Any(book=>String.IsNullOrEmpty(book.To)&&String.IsNullOrEmpty(book.Captured))){
                    hint.Text="请先在榜单管理中补齐同类各榜的统计结束日期或采集日期，以确定先后顺序。";return;
                }
                if(series.Any(book=>TopRows(book,n).Count==0)){hint.Text="部分期次缺少有效排名，暂时无法对比。";return;}
                current=Trend(series,n,mode,search.Text.Trim());
                hint.Text=a.Category+" · 按统计截止日或采集日排列。连续期数从最后一期向前计算。"+
                    (mode=="作品"?"各列为作品排名。":"各列为次数和覆盖率。")+" 周期重叠时不能累计。";
                summaryLine.Text=series.Count+" 期 · "+current.Rows.Count+" 行 · 选择行可查看各期作品";
                notes=new List<string[]>{new[]{"范围",hint.Text},new[]{"维度",mode+" · 前 "+n+" 名"}};
                notes.AddRange(series.Select(book=>new[]{book.Name,Period(book)+" · 采集 "+book.Captured+" · 分母 "+TopRows(book,n).Count}));
                BindTool(table,current);return;
            }
            bool cross=!SameGroup(a,b);
            var options=cross?new[]{"全部","仅 B","共有","仅 A"}:new[]{"全部","新增","连续入榜","退出"};
            if(!options.Contains(filter))filter=options[0];
            updating=true;status.ItemsSource=options;status.SelectedItem=filter;updating=false;
            var left=TopRows(a,n);var right=TopRows(b,n);
            if(left.Count==0||right.Count==0){hint.Text="至少一份榜单缺少有效排名，请检查导入数据或名次范围。";return;}
            hint.Text=CompareSummary(a,b)+"\nA  "+a.Name+" · "+Period(a)+"     B  "+b.Name+" · "+Period(b);
            var all=Comparison(left,right,mode,"全部",cross);
            var counts=options.Skip(1).Select(label=>label+" "+all.Rows.Count(r=>r.Cells[1]==label));
            current=new Result{Headers=all.Headers,Rows=all.Rows.Where(r=>(filter=="全部"||r.Cells[1]==filter)&&
                String.Join(" ",r.Cells).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0).ToList()};
            string basis="按榜单内作品 ID 去重，缺 ID 不作作品关联。达人优先使用账号，缺账号按昵称。覆盖率分母含无话题作品。";
            summaryLine.Text="A "+left.Count+" 条    B "+right.Count+" 条    "+String.Join("    ",counts)+"    显示 "+current.Rows.Count+" 行"+
                "    缺 ID "+(left.Concat(right).Count(p=>String.IsNullOrEmpty(p.Id)))+" 条";
            notes=new List<string[]>{new[]{"对比范围",hint.Text},new[]{"维度",mode+" · 前 "+n+" 名 · "+filter},
                new[]{"分母及命中",summaryLine.Text},new[]{"规则",basis},new[]{"排序说明","名次差为 A 名次减 B 名次，正值表示 B 排名靠前。"}};
            BindTool(table,current);
        };
        var leftPick=Pick(names,names[ai],v=>{ai=Array.IndexOf(names,v);refresh();},"A 榜（上期）");
        var rightPick=rightPickForTrend=Pick(names,names[bi],v=>{bi=Array.IndexOf(names,v);refresh();},"B 榜（本期）");
        DockIt(root,Flow(T("榜单对比",18,ink,true),T("A"),leftPick,B("⇄",()=>{
            updating=true;if(multi.IsChecked==true){updating=false;return;}var old=ai;leftPick.SelectedIndex=bi;rightPick.SelectedIndex=old;updating=false;refresh();
        }),T("B"),rightPick,T("前"),top,T("名")));
        DockIt(root,hint);
        status.SelectionChanged+=(o,e)=>{if(!updating&&status.SelectedItem!=null){filter=(string)status.SelectedItem;refresh();}};
        DockIt(root,Flow(Pick(new[]{"作品","达人","话题"},mode,x=>{mode=x;refresh();},"对比维度"),status,search,multi,
            B("更新对比",refresh,true)));
        DockIt(root,summaryLine);
        Action view=()=>OpenRecords(win,Choices(table),"榜单对比 · "+mode);
        var export=B("导出全部",()=>{if(current!=null)ExportTool(win,current,table,new List<string[]>(notes),false);});
        table.SelectionChanged+=(o,e)=>export.Content=table.SelectedItems.Count>0?"导出所选（"+table.SelectedItems.Count+"）":"导出全部";
        DockIt(root,Flow(B("查看所选作品",view,true),export,T("正值表示 B 排名靠前。按作品 ID 关联，达人缺账号时按昵称。",12,muted)),Dock.Bottom);
        root.Children.Add(table);
        table.MouseDoubleClick+=(o,e)=>{if(table.SelectedItem!=null)view();};
        multi.Checked+=(o,e)=>refresh();multi.Unchecked+=(o,e)=>refresh();
        search.TextChanged+=(o,e)=>refresh();top.TextChanged+=(o,e)=>refresh();
        refresh();win.ShowDialog();
    }
}
