using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using Forms = System.Windows.Forms;

public class Mark {
    public bool Star;
    public string Tags = "", Note = "", Stage = "";
    [ScriptIgnore] public bool Used { get { return Star || !String.IsNullOrWhiteSpace(Tags) ||
        !String.IsNullOrWhiteSpace(Note) || (!String.IsNullOrEmpty(Stage) && Stage != "未分类"); } }
}
public class Book {
    public string Name, Dir, File, Category="", From="", To="", Captured="", Edition="", Sheet="", Key="";
    [ScriptIgnore] public string Status="";
    [ScriptIgnore] public List<Post> Rows = new List<Post>();
}
public class State {
    public List<Book> Books = new List<Book>();
    public Dictionary<string, Mark> Marks = new Dictionary<string, Mark>();
    public List<SavedScope> Searches = new List<SavedScope>();
    public bool Dark;
    public int Current;
}
partial class Viewer {
    static Mutex instance;
    bool dirty, recovered, damagedBackup;
    string previous, libraryInfo="";
    static bool AcquireLibrary() {
        bool created;
        instance = new Mutex(false, @"Local\Shiguang_" + Importer.Token(Path.GetFullPath(store).ToUpperInvariant()), out created);
        return created;
    }
    State ParseState(string text) {
        var data=json.Deserialize<State>(text);
        if(data==null || data.Books==null || data.Marks==null ||
           data.Books.Any(b=>b==null || String.IsNullOrWhiteSpace(b.File)) ||
           data.Marks.Values.Any(v=>v==null)) throw new InvalidDataException("作品库结构不完整");
        data.Searches = data.Searches ?? new List<SavedScope>();
        data.Searches.RemoveAll(x=>x==null || x.Books==null || x.Rules==null);
        return data;
    }
    void ReadLibrary() {
        if(File.Exists(store)) previous = File.ReadAllText(store);
        if(previous!=null || File.Exists(store+".bak")) {
            try { if(previous==null) throw new IOException("作品库丢失"); s=ParseState(previous); }
            catch(Exception ex) {
                try {
                    if(!File.Exists(store+".bak")) throw new InvalidDataException("没有可用备份。");
                    s=ParseState(File.ReadAllText(store+".bak"));
                    libraryInfo="已从备份读取。首次保存时会保留故障文件。";
                } catch(Exception backupError) {
                    if(!interactive || MessageBox.Show("作品库和备份均无法读取。是否以空库打开？首次保存时会另存故障文件，原备份不会被覆盖。\n"+
                        ex.Message+"\n"+backupError.Message,"作品库恢复",MessageBoxButton.YesNo,MessageBoxImage.Warning,
                        MessageBoxResult.No)!=MessageBoxResult.Yes)
                        throw new InvalidDataException("原文件已保留，未打开作品库。");
                    s=new State{Current=-1};damagedBackup=true;
                    libraryInfo="已在空库中启动，请重新导入或从历史副本恢复。";
                }
                recovered=true;
            }
        }
        // 首次启动为空库，只读取用户明确导入的工作簿和素材目录。
        if(s.Current<0 || s.Current>=s.Books.Count) s.Current=-1;
        foreach(var b in s.Books) {
            if(String.IsNullOrWhiteSpace(b.Name)) b.Name=Path.GetFileNameWithoutExtension(b.File);
            if(String.IsNullOrWhiteSpace(b.Key)) b.Key=Importer.Token(b.File.ToUpperInvariant());
            b.Category=b.Category??"";
            if(!File.Exists(b.File)) b.Status="源表路径失效，请从榜单管理重新定位。";
        }
        foreach(var m in s.Marks.Values) {m.Tags=m.Tags??""; m.Note=m.Note??"";}
        foreach(var k in s.Marks.Where(x=>!x.Value.Used).Select(x=>x.Key).ToArray()) s.Marks.Remove(k);
    }
    string SuggestCategory(string name) {
        // 只在新导入时预填已有类目。用户留空的历史记录保持原样。
        return s.Books.Select(b=>b.Category)
            .Where(c=>!String.IsNullOrWhiteSpace(c) && name.StartsWith(c,StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c=>c.Length).FirstOrDefault()??"";
    }
    bool Save() {
        saveTimer.Stop();
        string temp=store+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            var current=File.Exists(store)?File.ReadAllText(store):null;
            if(previous!=current) {
                if(interactive) {
                    var conflict=store+".冲突-"+Guid.NewGuid().ToString("N")+".json";
                    File.WriteAllText(conflict,json.Serialize(s));
                    MessageBox.Show("磁盘上的作品库已变化，未覆盖。当前修改已另存，请核对后合并。\n"+conflict);
                    dirty=false;
                }
                return false;
            }
            var write=new State{Books=s.Books, Current=s.Current, Dark=s.Dark, Searches=s.Searches,
                Marks=s.Marks.Where(x=>x.Value.Used).ToDictionary(x=>x.Key,x=>x.Value)};
            string next=json.Serialize(write);
            if(previous!=next || recovered) {
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var writer=new StreamWriter(file)) {writer.Write(next);writer.Flush();file.Flush(true);}
                if(damagedBackup && File.Exists(store+".bak"))File.Copy(store+".bak",store+".备份故障-"+Guid.NewGuid().ToString("N"));
                if(current==null) File.Move(temp,store);
                else File.Replace(temp,store,recovered?store+".故障-"+Guid.NewGuid().ToString("N"):store+".bak");
                previous=next;
                if(recovered) libraryInfo=damagedBackup?"新库保存成功，故障文件已保留。":"已恢复作品库，原备份已保留。";
                damagedBackup=false;
                recovered=false;
            }
            dirty=false;
            return true;
        } catch(Exception ex) {
            dirty=true;
            if(interactive) MessageBox.Show("作品库保存失败，本次修改仍在窗口中。请确认磁盘空间及写入权限后重试。\n"+ex.Message);
            return false;
        } finally {try {if(File.Exists(temp))File.Delete(temp);} catch(IOException) {}}
    }
    void Changed() { dirty=true; saveTimer.Stop(); saveTimer.Start(); }
    string MarkKey(Post p) {
        if(!String.IsNullOrWhiteSpace(p.Id)) return p.Id;
        Book book;
        return "row:"+(origin.TryGetValue(p,out book)?book.Key:"")+":"+p.RowKey;
    }
    static readonly Mark Blank = new Mark();
    Mark ViewMark(Post p) {
        Mark m;
        return s.Marks.TryGetValue(MarkKey(p),out m)?m:Blank;
    }
    Mark M(Post p) {
        var key=MarkKey(p);
        Mark m;
        if(!s.Marks.TryGetValue(key,out m)) s.Marks[key]=m=new Mark();
        return m;
    }
    string BrowseTitle() {return s.Current<0?"全部作品":s.Books[s.Current].Name;}

    CancellationTokenSource scanToken = new CancellationTokenSource();
    bool scanning;
    TextBlock scanText;
    Button stopScan;
    string scanInfo="";
    void RefreshScanStatus() {
        foreach(var button in side.Children.OfType<Button>()) if(button!=stopScan) button.IsEnabled=!scanning;
        if(browsePanel!=null)browsePanel.IsEnabled=!scanning;
        scanText.Text=String.Join("\n",new[]{libraryInfo,scanInfo}.Where(v=>!String.IsNullOrEmpty(v)));
        stopScan.Visibility=scanning?Visibility.Visible:Visibility.Collapsed;
    }
    void FirstRender(object sender, EventArgs e) {ContentRendered-=FirstRender; ScanAll(true);}
    void LoadBook(Book b) {
        var result=Importer.Read(b.Dir,b.File,b.Sheet,CancellationToken.None,false);
        ApplyData(b,result);
        Reindex();
    }
    void ApplyData(Book b, ImportResult data) {
        b.Rows=data.Rows; b.Status=data.Summary;
        if(data.Warnings.Count>0)b.Status+="\n"+String.Join(" · ",data.Warnings.Take(3));
        if(String.IsNullOrEmpty(b.Sheet)) b.Sheet=data.Sheet;
        foreach(var p in b.Rows) {
            if(p.Images.Count>0) foreach(var path in p.Images) Importer.Stamps[path]=data.Stamps[path];
        }
    }
    void Reindex() {
        origin.Clear();
        var keep=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var b in s.Books) foreach(var p in b.Rows) {
            origin[p]=b;
            foreach(var path in p.Images) keep.Add(path);
        }
        string old;
        foreach(var path in Importer.Stamps.Keys.Where(k=>!keep.Contains(k))) Importer.Stamps.TryRemove(path,out old);
    }
    bool BeginScan(string text) {
        if(scanning) {MessageBox.Show("扫描正在进行，请等待完成或先取消。");return false;}
        if(active!=null) Back();
        scanToken.Dispose();scanToken=new CancellationTokenSource();
        scanning=true;
        scanInfo=text;
        RefreshScanStatus();
        return true;
    }
    void EndScan(string summary) {
        scanning=false;scanInfo=summary;
        if(active!=null) {Stop();active=null;}
        person="";Reindex();Home();StartWarm();
    }
    async void ScanAll(bool startup) {
        if(!BeginScan("正在读取榜单…")) return;
        Home();
        var token=scanToken.Token;
        var errors=new List<string>();
        try {
            foreach(var book in s.Books.ToArray()) {
                scanInfo="正在读取 "+book.Name;
                RefreshScanStatus();
                try {
                    var data=await Task.Run(()=>Importer.Read(book.Dir,book.File,book.Sheet,token,true),token);
                    token.ThrowIfCancellationRequested();
                    ApplyData(book,data);
                    if(data.Offline || data.Warnings.Count>0) errors.Add(book.Name+"："+data.Summary);
                } catch(OperationCanceledException) {throw;}
                catch(Exception ex) {book.Status="读取失败 "+ex.Message+(book.Rows.Count>0?"（保留上次结果）":"");errors.Add(book.Name+"："+book.Status);}
            }
            EndScan(errors.Count==0?"":errors.Count+" 份榜单需检查，请打开榜单管理");
            if(errors.Count>0 && !startup) MessageBox.Show(String.Join("\n",errors),"扫描结果");
        } catch(OperationCanceledException) { if(IsLoaded) EndScan("扫描已取消"); }
        catch(Exception ex) {scanning=false;scanInfo=ex.Message;RefreshScanStatus();}
    }

    void ManageBooks() {
        if(scanning) { MessageBox.Show("扫描完成后即可管理榜单。");return;}
        var panel=new StackPanel{Margin=new Thickness(16),Width=605};
        var dlg=Popup("榜单管理 · 路径、周期与导入质量",panel);
        foreach(var b in s.Books) {
            var item=b;
            var entry=new StackPanel();
            entry.Children.Add(T(item.Name+"   ·   "+item.Category+"   "+Period(item),15,ink,true));
            entry.Children.Add(Wrap(item.Status+"\n"+item.File+"\n"+item.Dir, muted));
            entry.Children.Add(Flow(B("编辑信息",()=>{dlg.Close();ImportBook(item,false,false);}),
                B("重连素材目录",()=>{dlg.Close();ImportBook(item,true,false);}),
                B("重新定位表格",()=>{dlg.Close();ImportBook(item,false,true);})));
            panel.Children.Add(Box(entry));
        }
        panel.Children.Add(B("＋ 导入新榜单",()=>{dlg.Close();Import();},true));
        var legacy=s.Marks.Where(k=>k.Key.Contains("/")&&!k.Key.StartsWith("row:")).ToArray();
        if(legacy.Length>0) {
            panel.Children.Add(Wrap("以下旧笔记仅有路径和名次。确认对应作品后再关联，旧键会保留在文件备份中。",muted));
            foreach(var mark in legacy) {
                var entry=mark;
                var matches=origin.Where(x=>x.Value.File+"/"+x.Key.Get("排名")==entry.Key).Select(x=>x.Key).ToArray();
                panel.Children.Add(Wrap(entry.Key+"  "+entry.Value.Tags+"  "+entry.Value.Note,ink));
                foreach(var target in matches) {
                    var p=target;
                    panel.Children.Add(B("关联到 "+p.Get("作者昵称")+" · "+Short(Caption(p),24),()=>{
                        if(ViewMark(p).Used) {MessageBox.Show("已有标记，未覆盖。");return;}
                        if(MessageBox.Show(Caption(p),"确认关联这条作品？",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
                        s.Marks[MarkKey(p)]=entry.Value; s.Marks.Remove(entry.Key);Changed();dlg.Close();Home();
                    }));
                }
            }
        }
        dlg.ShowDialog();
    }
    void Import() {ImportBook(null,true,true);}
    async void ImportBook(Book original,bool folder,bool sheet) {
        if(scanning) {MessageBox.Show("请等待扫描完成或先取消。");return;}
        string dir=original==null?"":original.Dir, file=original==null?"":original.File;
        if(folder) using(var fd=new Forms.FolderBrowserDialog{Description="选择素材文件夹（取消可只导入榜单）",SelectedPath=dir??"",ShowNewFolderButton=false}) {
            if(fd.ShowDialog()==Forms.DialogResult.OK) dir=fd.SelectedPath;
            else if(original!=null || MessageBox.Show("只导入榜单，暂不关联本地素材？","导入",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        }
        if(sheet) {
            var open=new Microsoft.Win32.OpenFileDialog{Filter="Excel 榜单|*.xlsx",Title="选择对应榜单"};
            if(open.ShowDialog(this)!=true) return;
            file=open.FileName;
        }
        var known=s.Books.FirstOrDefault(b=>String.Equals(Path.GetFullPath(b.File),Path.GetFullPath(file),StringComparison.OrdinalIgnoreCase));
        if(known!=null && original!=null && known!=original) {MessageBox.Show("该表格已关联另一份榜单。");return;}
        var prior=original??known;
        var book=new Book{Dir=dir,File=file,Name=prior==null?Path.GetFileNameWithoutExtension(file):prior.Name,
            Key=prior==null?Guid.NewGuid().ToString("N"):prior.Key};
        if(!BeginScan("正在准备导入预览…"))return;
        var token=scanToken.Token;
        try {
            var tabs=await Task.Run(()=>Importer.Sheets(file));
            token.ThrowIfCancellationRequested();
            if(tabs.Length==0)throw new InvalidDataException("未找到工作表。");
            var chosen=prior!=null&&tabs.Contains(prior.Sheet)?prior.Sheet:tabs[0];
            if(tabs.Length>1) {
                var choose=new StackPanel{Margin=new Thickness(18)};
                var pick=Popup("选择要读取的工作表",choose);
                choose.Children.Add(Pick(tabs,chosen,value=>chosen=value,"工作表"));
                choose.Children.Add(B("读取预览",()=>pick.DialogResult=true,true));
                if(pick.ShowDialog()!=true)return;
            }
            var data=await Task.Run(()=>Importer.Read(dir,file,chosen,token,true),token);
            token.ThrowIfCancellationRequested();
            var body=new StackPanel{Margin=new Thickness(18),Width=530};
            var window=Popup(prior==null?"预览新榜单":"更新榜单 · 保留原有关联",body);
            body.Children.Add(T(chosen+"  ·  "+data.Rows.Count+" 条",16,ink,true));
            body.Children.Add(Wrap(data.Summary,muted));
            foreach(var warn in data.Warnings.Take(4))body.Children.Add(Wrap(warn,amber));
            var name=FormText(body,"榜单名称",book.Name);
            var cat=FormText(body,"类目",prior==null?SuggestCategory(book.Name):prior.Category);
            var start=FormText(body,"统计开始",prior==null?"":prior.From);
            var end=FormText(body,"统计结束",prior==null?"":prior.To);
            var captured=FormText(body,"采集日期",prior==null?DateTime.Today.ToString("yyyy-MM-dd"):prior.Captured);
            var edition=FormText(body,"版本备注",prior==null?"":prior.Edition);
            body.Children.Add(Wrap("日期格式为 yyyy-MM-dd，未知可留空。对比时会标注周期重叠。",muted));
            body.Children.Add(B("确认导入",()=>{
                DateTime dt;
                if(name.Text.Trim()=="" || new[]{start,end,captured}.Any(t=>t.Text.Trim()!="" &&
                    !DateTime.TryParseExact(t.Text.Trim(),"yyyy-MM-dd",StatCulture,System.Globalization.DateTimeStyles.None,out dt))
                    || (end.Text.Trim()!="" && String.CompareOrdinal(start.Text.Trim(),end.Text.Trim())>0)) {
                    MessageBox.Show("请检查名称和日期范围。");return;
                }
                book.Name=name.Text.Trim();book.Category=cat.Text.Trim();book.From=start.Text.Trim();
                book.To=end.Text.Trim();book.Captured=captured.Text.Trim();book.Edition=edition.Text.Trim();
                window.DialogResult=true;
            },true));
            if(window.ShowDialog()!=true) return;
            book.Sheet=chosen;
            ApplyData(book,data);
            if(prior==null) s.Books.Add(book); else s.Books[s.Books.IndexOf(prior)]=book;
            s.Current=s.Books.IndexOf(book);
            EndScan("已导入 "+book.Rows.Count+" 条");
            Changed(); Save();
        } catch(OperationCanceledException) {scanInfo="导入取消";}
        catch(Exception ex) {MessageBox.Show(ex.Message,"无法导入");}
        finally { if(scanning){scanning=false;scanInfo="未更新榜单";RefreshScanStatus();} }
    }
    TextBox FormText(Panel body,string label,string value) {
        var t=Input(label,354);t.Text=value??"";
        var l=T(label,13,muted);l.Width=105;body.Children.Add(Row(l,t));return t;
    }
    static string Short(string text,int max) {return text.Length>max?text.Substring(0,max-1)+"…":text;}
    static string Period(Book b) {
        return String.IsNullOrEmpty(b.From)&&String.IsNullOrEmpty(b.To)?"周期未标注":b.From+" 至 "+b.To;
    }
}
