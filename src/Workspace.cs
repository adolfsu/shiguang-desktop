using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Threading.Tasks;

public class SavedScope {
    public string Name,Keyword,Kind;
    public bool Unique;
    public int Hours,Cut;
    public List<string> Books;
    public Dictionary<string,string> Rules;
}
partial class Viewer {
    static readonly string[] Stages={"未分类","待拆解","待测试","已复盘"};
    string StageOf(Post p) {
        var v=ViewMark(p).Stage;return Stages.Contains(v)?v:Stages[0];
    }
    static string MergeTags(string a,string b) {
        return String.Join(" ",(a+" "+b).Split(new[]{' ','\t','\n','，',','},StringSplitOptions.RemoveEmptyEntries).Distinct());
    }
    SavedScope CurrentScope(string name) {
        return new SavedScope{Name=name,Keyword=keyword,Kind=kind,Unique=unique,Hours=hours,Cut=cut,
            Books=s.Books.Where(range.Contains).Select(b=>b.Key).ToList(),Rules=rules.ToDictionary(r=>r.Key,r=>r.Value.Item3)};
    }
    bool RestoreScope(SavedScope saved) {
        var matches=s.Books.Where(b=>saved.Books.Contains(b.Key)).ToList();
        if(matches.Count==0||matches.Count!=saved.Books.Count)return false;
        var parsed=new Dictionary<string,Tuple<double,double,string>>();
        foreach(var pair in saved.Rules) {
            var parts=(pair.Value??"").Split('~');
            if(parts.Length!=2||!filters.Contains(pair.Key)||parts.Any(v=>!MetricRange.ValidInput(v)))return false;
            parsed[pair.Key]=Tuple.Create(Num(parts[0]),Num(parts[1]),pair.Value);
        }
        range=new HashSet<Book>(matches); rules=parsed;
        keyword=saved.Keyword??"";kind=saved.Kind??"全部类型";unique=saved.Unique;
        hours=Math.Max(1,Math.Min(24,saved.Hours));cut=Math.Max(0,Math.Min(23,saved.Cut));
        pinned=null;tableWord="";galleryPage=0;pickedTopics.Clear();
        return true;
    }
    void Presets() {
        var body=new StackPanel{Width=520,Margin=new Thickness(20)};
        var dialog=Popup("筛选方案",body);
        body.Children.Add(T("保存当前筛选",16,ink,true));
        body.Children.Add(Wrap("保存所选榜单、去重方式、作品形式、关键词、组合条件及时段。聚焦子集和表内查找不保存。",muted));
        var name=FormText(body,"方案名称","");
        body.Children.Add(B("保存为新方案",()=>{
            string text=name.Text.Trim();
            if(text==""||s.Searches.Any(p=>p.Name==text)){MessageBox.Show("请输入不重复的名称。");return;}
            s.Searches.Add(CurrentScope(text));Changed();dialog.Close();
        },true));
        foreach(var item in s.Searches.ToArray()){
            var p=item;
            var row=new StackPanel();
            row.Children.Add(T(p.Name,14,ink,true));
            row.Children.Add(Wrap(p.Books.Count+" 份榜单 · "+p.Kind+" · "+(p.Unique?"作品去重":"上榜记录")+" "+p.Keyword+
                "  "+String.Join("  ",p.Rules.Select(k=>k.Key+k.Value)),muted));
            row.Children.Add(Row(B("应用",()=>{
                if(!RestoreScope(p)){MessageBox.Show("部分榜单或条件已失效，未改变当前筛选。");return;}
                dialog.Close();BuildReport();
            },true),B("移除方案",()=>{
                if(MessageBox.Show("移除方案「"+p.Name+"」？","筛选方案",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                s.Searches.Remove(p);Changed();dialog.Close();
            })));
            body.Children.Add(Box(row));
        }
        dialog.ShowDialog();
    }

    Window ToolPanel(string title,DockPanel body) {
        return new Window{Title=title,Owner=this,Content=body,Opacity=interactive?1:0,ShowActivated=interactive,ShowInTaskbar=false,Resources=Resources,FontFamily=FontFamily,FontSize=13,
            Width=Math.Min(1110,SystemParameters.WorkArea.Width-30),Height=Math.Min(770,SystemParameters.WorkArea.Height-30),
            MinWidth=760,MinHeight=510,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=bg,Foreground=ink};
    }
    DataGrid ToolGrid() {
        return new DataGrid {AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,
            EnableRowVirtualization=true,EnableColumnVirtualization=true,SelectionMode=DataGridSelectionMode.Extended,
            SelectionUnit=DataGridSelectionUnit.FullRow,HeadersVisibility=DataGridHeadersVisibility.Column,
            Background=paper,RowBackground=paper,AlternatingRowBackground=panelAlt,Foreground=ink,RowHeight=39,
            HorizontalGridLinesBrush=subtleLine,GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,
            BorderBrush=cardBorder,ColumnHeaderHeight=38,Margin=new Thickness(3,10,3,6)};
    }
    void BindTool(DataGrid table,Result result) {
        table.ItemsSource=null;table.Columns.Clear();
        for(int i=0;i<result.Headers.Length;i++){
            var binding=new Binding("Cells["+i+"]"){Mode=BindingMode.OneWay};
            var style=new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.ToolTipProperty,binding));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
            style.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center));
            style.Setters.Add(new Setter(TextBlock.PaddingProperty,new Thickness(9,0,9,0)));
            style.Setters.Add(new Setter(TextBlock.ForegroundProperty,ink));
            var label=result.Headers[i];
            table.Columns.Add(new DataGridTextColumn{Header=label,Binding=binding,CanUserSort=false,
                ElementStyle=style,Width=i==0?213:label=="标签"||label.Contains("笔记")||label=="作者账号"?160:121});
        }
        table.FrozenColumnCount=1;table.ItemsSource=result.Rows;
    }
    static List<Record> Choices(DataGrid t) {return t.SelectedItems.Cast<Record>().ToList();}
    void OpenRecords(Window win,List<Record> rows,string title) {
        var posts=LinkedPosts(rows);
        if(posts.Count==0){MessageBox.Show("请先选中有作品的行。");return;}
        win.Close();Switch(-1);unique=false;FocusRows(posts,title);Drill(posts,title);
    }
    async void ExportTool(Window win,Result result,DataGrid table,List<string[]> info,bool personal) {
        var selected=Choices(table);
        var records=selected.Count>0?selected:result.Rows.ToList();
        if(records.Count==0)return;
        var picker=new Microsoft.Win32.SaveFileDialog{Filter="Excel 工作簿|*.xlsx",FileName="拾光-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".xlsx"};
        if(picker.ShowDialog(win)!=true)return;
        var file=picker.FileName;
        var posts=LinkedPosts(records);
        var map=posts.ToDictionary(p=>p,p=>origin[p].Name);
        var annotations=personal?posts.ToDictionary(p=>p,p=>new Mark{Note=ViewMark(p).Note,Stage=StageOf(p),Tags=ViewMark(p).Tags}):null;
        info.Add(new[]{"导出范围",selected.Count>0?"已选 "+selected.Count+" 行":"当前结果全部"});
        info.Add(new[]{"附带个人笔记",personal?"是":"否"});
        var headers=result.Headers;
        try {
            await Task.Run(()=>Workbook.Write(file,headers,records.Select(r=>r.Cells).ToList(),posts,p=>map[p],info,annotations));
            MessageBox.Show("已导出 "+records.Count+" 行统计和 "+posts.Count+" 条关联记录。");
        } catch(Exception ex) {MessageBox.Show(ex.Message,"导出失败");}
    }
    void UpdateWork(List<Post> posts,string label,string stage) {
        foreach(var p in posts){
            var m=M(p);m.Star=true;
            if(stage!="不改进度")m.Stage=stage;
            if(label.Trim()!="")m.Tags=MergeTags(m.Tags,label);
        }
        Changed();
    }
    Result WorkRows(string search,string stage,bool authors,bool includeAll) {
        var posts=s.Books.SelectMany(b=>b.Rows).Where(p=>includeAll||ViewMark(p).Used)
            .Where(p=>stage=="全部进度"||StageOf(p)==stage)
            .Where(p=>search==""||(SearchText(p)+" "+ViewMark(p).Tags+" "+ViewMark(p).Note).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)
            .GroupBy(MarkKey).Select(g=>g.First()).ToList();
        var result=new Result{Headers=authors?new[]{"达人","涉及作品数","作者账号","待拆解","待测试","已复盘"}:
            new[]{"作品文案","进度","标签","达人","来源榜单","收藏"}};
        if(authors) {
            foreach(var g in posts.GroupBy(Author).OrderByDescending(g=>g.Count())){
                var group=g.ToList();
                result.Rows.Add(new Record{Posts=group,Cells=new[]{g.First().Get("作者昵称"),group.Count.ToString(),g.First().Get("作者账号")}
                    .Concat(Stages.Skip(1).Select(st=>group.Count(p=>StageOf(p)==st).ToString())).ToArray()});
            }
        } else foreach(var p in posts) result.Rows.Add(new Record{Posts=new List<Post>{p},Cells=new[]{Caption(p),StageOf(p),
            ViewMark(p).Tags,p.Get("作者昵称"),origin[p].Name,ViewMark(p).Star?"★":"—"}});
        return result;
    }
    void Workbench() {
        if(scanning)return;
        var root=new DockPanel{Margin=new Thickness(18)};
        var win=ToolPanel("选题与复盘",root);
        var table=ToolGrid();var label=T("",13,link,true);
        var queryBox=Input("查作品、达人、标签、笔记",215);
        bool authors=false,all=false,changed=false;
        string stage="全部进度",next="不改进度";
        var notes=new CheckBox{Content="附带个人笔记",Foreground=ink,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8)};
        Result current=null;
        Action reload=()=>{current=WorkRows(queryBox.Text.Trim(),stage,authors,all);BindTool(table,current);
            label.Text=current.Rows.Count+" 行 · "+LinkedPosts(current.Rows).Count+" 条作品";};
        DockIt(root,Flow(T("选题与复盘",19,ink,true),Pick(new[]{"已标记","全部作品"},"已标记",x=>{all=x=="全部作品";reload();},"作品范围"),
            Pick(new[]{"逐条查看","按达人汇总"},"逐条查看",x=>{authors=x=="按达人汇总";reload();},"查看方式"),
            Pick(new[]{"全部进度"}.Concat(Stages),stage,x=>{stage=x;reload();},"进度"),queryBox,label));
        queryBox.TextChanged+=(o,e)=>reload();
        var extra=Input("批量追加标签，空格分隔",195);
        DockIt(root,Flow(B("全选",table.SelectAll),B("取消选择",table.UnselectAll),
            Pick(new[]{"不改进度"}.Concat(Stages),next,x=>next=x,"修改进度"),extra,B("收藏并应用到所选",()=>{
                var selected=LinkedPosts(Choices(table));if(selected.Count==0){MessageBox.Show("请先选择作品。");return;}
                UpdateWork(selected,extra.Text,next);changed=true;extra.Clear();reload();
            },true)));
        Action view=()=>OpenRecords(win,Choices(table),"选题清单");
        var export=B("导出全部",()=>ExportTool(win,current,table,new List<string[]>{new[]{"范围",(all?"全部作品":"已标记")+" · "+stage},
            new[]{"统计口径","作品去重。所选达人包含当前筛选命中的作品。"}},notes.IsChecked==true));
        table.SelectionChanged+=(o,e)=>export.Content=table.SelectedItems.Count>0?"导出所选（"+table.SelectedItems.Count+"）":"导出全部";
        DockIt(root,Flow(B("查看所选作品",view,true),notes,export,T("可按 Ctrl / Shift 多选，编辑笔记请打开作品。",12,muted)),Dock.Bottom);
        root.Children.Add(table);table.MouseDoubleClick+=(o,e)=>{if(table.SelectedItem!=null)view();};
        reload();win.ShowDialog();
        if(changed&&ready&&drillPosts==null)Apply();
        else if(changed&&report!=null&&drillPosts==null)RefreshReport();
    }
}
