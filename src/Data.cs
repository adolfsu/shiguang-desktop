using System.Threading;
using System.Collections.Concurrent;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Xml;
using System.Xml.Linq;

public class Post
{
    public string RowKey=Guid.NewGuid().ToString("N"), Cover="", Search="";
    [ScriptIgnore] public string[] ParsedTopics;
    [ScriptIgnore] public ConcurrentDictionary<string,MetricRange> Metrics=new ConcurrentDictionary<string,MetricRange>();
    public string Id = "", Video = "", Folder = "";
    public List<string> Images = new List<string>();
    public Dictionary<string,string> Fields = new Dictionary<string,string>();
    public string Get(string key)
    {
        string value;
        return key != null && Fields.TryGetValue(key, out value) ? value ?? "" : "";
    }
}

public static class Importer
{
    public static readonly ConcurrentDictionary<string,string> Stamps=new ConcurrentDictionary<string,string>();
    static readonly Regex LinkId = new Regex(@"(?:/(?:video|note)/|[?&](?:modal_id|aweme_id|item_id)=|^)([0-9]{15,22})(?![0-9])", RegexOptions.IgnoreCase);
    static readonly Regex FileId = new Regex(@"(?<![0-9])([0-9]{15,22})(?![0-9])");
    static readonly Regex PictureIndex = new Regex(@"[_-]([0-9]+)\.[^.]+$");
    static readonly string[] Pictures = { ".jpeg", ".jpg", ".png", ".bmp", ".gif", ".webp" };
    static readonly string[] Videos = { ".mp4", ".m4v", ".mov", ".avi", ".wmv", ".mkv", ".webm" };

    static XElement ReadXml(ZipArchiveEntry entry)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 64000000 };
        using (var stream = entry.Open())
        using (var xml = XmlReader.Create(stream, settings)) return XElement.Load(xml);
    }

    static string Text(XElement node)
    {
        return String.Concat(node.Descendants(node.Name.Namespace + "t").Select(x => x.Value));
    }

    static List<Post> ReadRows(string path,string chosen,ImportResult result,CancellationToken token)
    {
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var book = new ZipArchive(file, ZipArchiveMode.Read))
        {
            var strings = new List<string>();
            var shared = book.GetEntry("xl/sharedStrings.xml");
            if (shared != null) strings.AddRange(ReadXml(shared).Elements().Where(e => e.Name.LocalName == "si").Select(Text));
            var tabs=Tabs(book);
            if(!String.IsNullOrEmpty(chosen)&&!tabs.ContainsKey(chosen))throw new InvalidDataException("工作表已变更，请重新选择表格。");
            var meta=book.GetEntry("xl/workbook.xml");
            bool oldEpoch=meta!=null && ReadXml(meta).Descendants().Any(e=>e.Name.LocalName=="workbookPr"&&
                new[]{"1","true"}.Contains((string)e.Attribute("date1904")));
            foreach(var pair in tabs.Where(t=>String.IsNullOrEmpty(chosen)||t.Key==chosen))
            {
                var part=book.GetEntry(pair.Value);
                result.Sheet=pair.Key;
                var sheet = ReadXml(part);
                XNamespace ns = sheet.Name.Namespace;
                var relations=Relationships(book,"xl/worksheets/_rels/"+part.Name+".rels");
                var links=new Dictionary<string,string>();
                foreach(var link in sheet.Descendants(ns+"hyperlink")) {
                    var rid=(string)link.Attributes().FirstOrDefault(a=>a.Name.LocalName=="id");
                    if(rid!=null&&relations.ContainsKey(rid))links[(string)link.Attribute("ref")??""]=relations[rid];
                }
                Dictionary<int,string> header = null;
                var posts = new List<Post>();
                foreach (var row in sheet.Descendants(ns + "row"))
                {
                    token.ThrowIfCancellationRequested();
                    var cells = new Dictionary<int,string>();
                    int column = 0;
                    foreach (var cell in row.Elements(ns + "c"))
                    {
                        int position = 0;
                        foreach (char c in (string)cell.Attribute("r") ?? "")
                        {
                            if (c < 'A' || c > 'Z') break;
                            position = position * 26 + c - 'A' + 1;
                        }
                        column = position > 0 ? position : column + 1;
                        string type = (string)cell.Attribute("t");
                        string value = (string)cell.Element(ns + "v") ?? "";
                        int i;
                        if (type == "inlineStr") value = Text(cell);
                        else if (type == "s" && int.TryParse(value, out i) && i >= 0 && i < strings.Count) value = strings[i];
                        string field,url;
                        if(header!=null && header.TryGetValue(column,out field)) {
                            if(field=="作品链接" && !LinkId.IsMatch(value) &&
                                links.TryGetValue((string)cell.Attribute("r")??"",out url) && LinkId.IsMatch(url)) value=url;
                            double serial;
                            if(field=="发布时间"&&(type==null||type=="n") &&
                                Double.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out serial)
                                && serial>0&&serial<2957000)
                                value=DateTime.FromOADate(serial+(oldEpoch?1462:0)).ToString("yyyy-MM-dd HH:mm");
                        }
                        cells[column] = value.Trim();
                    }
                    if (header == null)
                    {
                        if (cells.ContainsValue("作品链接")) {
                            header=cells;
                            foreach(var dupe in cells.Where(c=>c.Value!="").GroupBy(c=>c.Value).Where(g=>g.Count()>1).ToList()) {
                                result.Warnings.Add("重复列已另命名："+dupe.Key);
                                foreach(var item in dupe.Skip(1))header[item.Key]=dupe.Key+"_"+item.Key;
                            }
                        }
                        continue;
                    }
                    var post = new Post();
                    foreach (var label in header)
                    {
                        string value;
                        if (label.Value.Length > 0) post.Fields[label.Value] = cells.TryGetValue(label.Key, out value) ? value : "";
                    }
                    if (post.Get("作品链接") == "" && post.Get("排名") == "" && post.Get("作者昵称") == "" && post.Get("纯文案") == "") continue;
                    // 作品 ID 始终作为文本处理，避免 19 位数字丢失精度。
                    post.Id = LinkId.Match(post.Get("作品链接")).Groups[1].Value;
                    posts.Add(post);
                }
                if (posts.Count != 0) return posts;
            }
            throw new InvalidDataException("没有找到有效作品，请检查榜单是否包含“作品链接”列和作品数据。");
        }
    }

    static IEnumerable<FileInfo> Files(DirectoryInfo root,ImportResult result,CancellationToken token)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(root);
        while (pending.Count != 0)
        {
            token.ThrowIfCancellationRequested();
            var dir = pending.Pop();
            FileSystemInfo[] entries;
            try { entries = dir.GetFileSystemInfos(); }
            catch (UnauthorizedAccessException) { if (dir == root) throw; result.Unread++;continue; }
            catch (IOException) { if (dir == root) throw; result.Unread++;continue; }
            foreach (var entry in entries)
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) {result.Unread++;continue;}
                if (entry is DirectoryInfo) pending.Push((DirectoryInfo)entry);
                else if (entry is FileInfo) yield return (FileInfo)entry;
            }
        }
    }

    static string Field(Dictionary<string,object> data, string key)
    {
        object value;
        return data.TryGetValue(key, out value) ? Convert.ToString(value) ?? "" : "";
    }
    public static IEnumerable<string> TransferFiles(string folder,HashSet<string> ids,CancellationToken token) {
        var result=new ImportResult();
        foreach(var f in Files(new DirectoryInfo(folder),result,token)) {
            var ext=f.Extension.ToLowerInvariant();
            if(ext!=".json"&&!Pictures.Contains(ext)&&!Videos.Contains(ext))continue;
            var id=FileId.Match(f.Name);
            if(!id.Success)id=FileId.Match(f.Directory.Name);
            if(id.Success&&ids.Contains(id.Value)&&f.Length>0)yield return f.FullName;
        }
        if(result.Unread>0)throw new IOException("部分素材目录无法读取，未生成迁移包。");
    }

    static int Order(string path)
    {
        if (Path.GetFileNameWithoutExtension(path).EndsWith(".cover", StringComparison.OrdinalIgnoreCase)) return -1;
        int i;
        return int.TryParse(PictureIndex.Match(path).Groups[1].Value, out i) ? i : int.MaxValue;
    }

    public static string Token(string text)
    {
        using(var hash=System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Replace("-","");
    }
    static Dictionary<string,string> Relationships(ZipArchive zip,string name)
    {
        var entry=zip.GetEntry(name);
        return entry==null?new Dictionary<string,string>():ReadXml(entry).Elements()
            .Where(x=>x.Attribute("Id")!=null).ToDictionary(x=>(string)x.Attribute("Id"),x=>(string)x.Attribute("Target"));
    }
    static Dictionary<string,string> Tabs(ZipArchive zip)
    {
        var result=new Dictionary<string,string>();
        var rel=Relationships(zip,"xl/_rels/workbook.xml.rels");
        var workbook=zip.GetEntry("xl/workbook.xml");
        if(workbook!=null)
        foreach(var sheet in ReadXml(workbook).Descendants().Where(x=>x.Name.LocalName=="sheet")) {
            string key=(string)sheet.Attributes().FirstOrDefault(a=>a.Name.LocalName=="id"), path;
            if(key==null || !rel.TryGetValue(key,out path))continue;
            path=path.StartsWith("/")?path.TrimStart('/'):"xl/"+path;
            if(zip.GetEntry(path)!=null && path.StartsWith("xl/worksheets/")) result[(string)sheet.Attribute("name")]=path;
        }
        if(result.Count==0)foreach(var item in zip.Entries.Where(x=>Regex.IsMatch(x.FullName,@"^xl/worksheets/sheet\d+\.xml$")))result[item.Name]=item.FullName;
        return result;
    }
    public static string[] Sheets(string path) {
        using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
        using(var zip=new ZipArchive(fs,ZipArchiveMode.Read)) return Tabs(zip).Keys.ToArray();
    }
    static bool Metadata(Post post,string path)
    {
        try {
            var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(path));
            if(data==null || Field(data,"id")!=post.Id) return false;
            string description=Field(data,"description");
            post.Fields["本地时间戳"]=Field(data,"timestamp");
            post.Fields["本地文案"]=description.Length==0?Field(data,"title"):description;
            post.Fields["本地点赞"]=Field(data,"like_count");
            post.Fields["本地评论"]=Field(data,"comment_count");
            return true;
        } catch(Exception e) {
            if(e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
               e is InvalidOperationException || e is FormatException) return false;
            throw;
        }
    }

    public static List<Post> Load(string folder,string xlsx) {
        var data=Read(folder,xlsx,null,CancellationToken.None,false);
        foreach(var pair in data.Stamps) Stamps[pair.Key]=pair.Value;
        return data.Rows;
    }
    public static ImportResult Read(string folder,string file,string sheet,CancellationToken token,bool incremental) {
        var data=new ImportResult();
        var cacheRoot=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"索引缓存");
        if(String.IsNullOrEmpty(sheet)) {
            var tabs=Sheets(file);
            if(tabs.Length==1)sheet=tabs[0];
        }
        var fingerprint=Token(file.ToUpperInvariant()+"|"+sheet+"|"+folder);
        var index=Path.Combine(cacheRoot,fingerprint+".json");
        var manifest=new JavaScriptSerializer{MaxJsonLength=64000000};
        var stamp=new FileInfo(file);
        string version=stamp.LastWriteTimeUtc.Ticks+":"+stamp.Length+":3";
        var old=new ScanIndex();
        if(incremental && File.Exists(index)) try {
            var saved=manifest.Deserialize<ScanIndex>(File.ReadAllText(index));
            if(saved!=null && saved.Version==version && saved.Original!=null && saved.Meta!=null) old=saved;
        } catch(Exception) { data.Warnings.Add("旧索引无法读取，已重新扫描"); }
        token.ThrowIfCancellationRequested();
        var next=new ScanIndex{Version=version};
        if(old.Original!=null){
            data.Rows=manifest.Deserialize<List<Post>>(old.Original);
            data.Sheet=old.Sheet; data.Warnings.AddRange(old.Warnings);
        } else data.Rows=ReadRows(file,sheet,data,token);
        next.Sheet=data.Sheet;next.Warnings.AddRange(data.Warnings);
        if(incremental) next.Original=old.Original??manifest.Serialize(data.Rows);
        foreach(var group in data.Rows.Where(p=>p.Id=="").GroupBy(p=>Token(String.Join("\n",new[]{
            p.Get("作品链接"),p.Get("作者账号"),p.Get("作者昵称"),p.Get("发布时间"),p.Get("纯文案"),p.Get("图文信息（原始文案）")})))) {
            int i=0;
            foreach(var p in group)p.RowKey=Token(data.Sheet+"|"+group.Key+"|"+(++i));
            if(i>1)data.Warnings.Add("存在无法区分的无 ID 作品，已按出现次序分开，重排后请核对笔记。");
        }
        var byId=data.Rows.Where(p=>p.Id!="").ToLookup(p=>p.Id,StringComparer.Ordinal);
        if(!Directory.Exists(folder)) data.Offline=true;
        else try {
            foreach(var f in Files(new DirectoryInfo(folder),data,token)) {
                token.ThrowIfCancellationRequested();
                var ext=f.Extension.ToLowerInvariant();
                if(ext!=".json"&&!Pictures.Contains(ext)&&!Videos.Contains(ext))continue;
                var id=FileId.Match(f.Name);
                if(!id.Success) id=FileId.Match(f.Directory.Name);
                if(!id.Success||!byId.Contains(id.Value)||f.Length==0)continue;
                string path=f.FullName, revision=f.LastWriteTimeUtc.Ticks+":"+f.Length;
                foreach(var p in byId[id.Value]) {
                    if(ext==".json") {
                        string key=path+"|"+revision;
                        Dictionary<string,string> fields;
                        if(old.Meta.TryGetValue(key,out fields)) {
                            foreach(var pair in fields)p.Fields[pair.Key]=pair.Value;
                            data.Reused++;
                        } else {
                            if(f.Length>2097152 || !Metadata(p,path)){data.Unread++;continue;}
                            fields=p.Fields.Where(k=>LocalFields.Contains(k.Key)).ToDictionary(k=>k.Key,k=>k.Value);
                        }
                        next.Meta[key]=fields;
                        continue;
                    }
                    if(Videos.Contains(ext)) p.Video=path;
                    else {
                        if(Order(path)==-1)p.Cover=path;
                        else p.Images.Add(path);
                        data.Stamps[path]=revision;
                    }
                    p.Folder=f.DirectoryName;
                }
            }
        } catch(UnauthorizedAccessException) {data.Offline=true;}
          catch(IOException) {data.Offline=true;}
        foreach(var p in data.Rows) {
            p.Images=p.Images.OrderBy(Order).ThenBy(x=>x,StringComparer.OrdinalIgnoreCase).ToList();
            if(p.Video!="" && p.Cover!="")p.Images.Insert(0,p.Cover);
            p.Search=String.Join(" ",p.Fields.Values)+" "+p.Id;
        }
        if(data.Unread>0)data.Warnings.Add("有文件或子目录无法读取，请核对权限与元数据。");
        if(incremental&&!data.Offline && (old.Original==null || old.Meta.Count!=next.Meta.Count || next.Meta.Keys.Any(k=>!old.Meta.ContainsKey(k)))) {
            string temp=index+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                token.ThrowIfCancellationRequested();
                Directory.CreateDirectory(cacheRoot);
                File.WriteAllText(temp,manifest.Serialize(next));
                if(File.Exists(index))File.Replace(temp,index,null);else File.Move(temp,index);
            } catch(OperationCanceledException){throw;}
              catch(Exception){data.Warnings.Add("索引未保存，下次将重新扫描");}
            finally {try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}}
        }
        return data;
    }
    static readonly string[] LocalFields={"本地时间戳","本地文案","本地点赞","本地评论"};
}
public class ScanIndex {
    public string Original,Version,Sheet;
    public List<string> Warnings=new List<string>();
    public Dictionary<string,Dictionary<string,string>> Meta=new Dictionary<string,Dictionary<string,string>>();
}
public class ImportResult {
    public string Sheet;
    public bool Offline;
    public int Unread,Reused;
    public List<string> Warnings=new List<string>();
    public List<Post> Rows;
    public Dictionary<string,string> Stamps=new Dictionary<string,string>();
    public string Summary {
        get {
            int matched=Rows.Count(p=>p.Video!=""||p.Images.Count>0), ids=Rows.Count(p=>p.Id!="");
            return (Offline?"素材目录离线 · ":"")+"匹配 "+matched+"/"+Rows.Count+
                " · 无 ID "+(Rows.Count-ids)+" · 重复 ID "+(ids-Rows.Where(p=>p.Id!="").Select(p=>p.Id).Distinct().Count())+
                " · 未读 "+Unread+" · 复用元数据 "+Reused+" · 待核对 "+Rows.Count(p=>p.Get("核对备注")!="");
        }
    }
}
