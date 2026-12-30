using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;

public class TransferEntry {
    public string Path, Hash;
    public long Size;
}
public class TransferManifest {
    public string Format="ShiguangWorkspace", AppVersion=Viewer.ProductVersion, CreatedUtc;
    public int Version=1;
    public State Library;
    public List<TransferEntry> Files=new List<TransferEntry>();
}
public static class WorkspaceTransfer {
    const int MaxFiles=100000, MaxManifest=16000000;
    const long MaxBytes=1099511627776L;
    static JavaScriptSerializer Json() {return new JavaScriptSerializer{MaxJsonLength=MaxManifest};}
    static string Digest(Stream stream,CancellationToken token) {
        using(var hash=SHA256.Create()) {
            byte[] buffer=new byte[131072];int count;
            while((count=stream.Read(buffer,0,buffer.Length))>0) {token.ThrowIfCancellationRequested();hash.TransformBlock(buffer,0,count,buffer,0);}
            hash.TransformFinalBlock(buffer,0,0);return BitConverter.ToString(hash.Hash).Replace("-","");
        }
    }
    static string Local(string root,string relative) {
        if(String.IsNullOrEmpty(relative)||relative.Length>220||relative.Contains("\\")||
            relative.Split('/').Any(p=>p.Length==0||p=="."||p==".."||p.IndexOfAny(Path.GetInvalidFileNameChars())>=0||p.EndsWith(".")||p.EndsWith(" ")))
            throw new InvalidDataException("迁移包包含无效路径。");
        string target=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
        if(!target.StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("迁移包路径超出目标目录。");
        return target;
    }
    static void CheckState(State state) {
        if(state==null||state.Books==null||state.Marks==null||state.Searches==null||
            state.Books.Any(b=>b==null||String.IsNullOrWhiteSpace(b.Key)||String.IsNullOrWhiteSpace(b.File)||String.IsNullOrWhiteSpace(b.Name))||
            state.Books.Select(b=>b.Key).Distinct().Count()!=state.Books.Count||
            state.Marks.Values.Any(m=>m==null)||state.Searches.Any(p=>p==null||p.Books==null||p.Rules==null)||
            state.Current < -1 || state.Current>=state.Books.Count)
            throw new InvalidDataException("迁移包作品库结构不完整。");
    }
    static void PlainFile(string path) {
        for(var item=new FileInfo(path) as FileSystemInfo;item!=null;) {
            if((item.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("迁移不支持链接文件或链接目录，请改用实际文件。");
            var file=item as FileInfo;
            item=file!=null?file.Directory:((DirectoryInfo)item).Parent;
        }
    }
    public static void Export(State original,string output,CancellationToken token,Action<string> progress) {
        var state=Json().Deserialize<State>(Json().Serialize(original));
        CheckState(state);
        var manifest=new TransferManifest{Library=state,CreatedUtc=DateTime.UtcNow.ToString("o")};
        var sources=new Dictionary<string,string>();
        var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var folders=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var rows=new Dictionary<Book,List<Post>>();
        foreach(var book in original.Books) {
            progress("正在检查榜单与素材…");token.ThrowIfCancellationRequested();
            foreach(var path in book.Rows.SelectMany(p=>p.Images.Concat(new[]{p.Video,p.Cover})).Where(p=>!String.IsNullOrEmpty(p)))
                if(!File.Exists(path))throw new IOException("已加载的素材文件缺失，请重新扫描并核对后再导出。");
            var data=Importer.Read(book.Dir,book.File,book.Sheet,token,false);
            if(data.Unread>0)throw new IOException("部分素材无法读取，请检查后再导出。");
            rows[book]=data.Rows;
        }
        for(int i=0;i<state.Books.Count;i++) {
            token.ThrowIfCancellationRequested();
            var book=state.Books[i];
            string source=Path.GetFullPath(book.File),relative;
            if(!File.Exists(source))throw new FileNotFoundException("榜单源文件缺失，请先在榜单管理重新定位。");
            if(!files.TryGetValue(source,out relative)) {
                relative="books/"+files.Count+".xlsx"; files[source]=relative;sources.Add(relative,source);
            }
            book.File=relative;
            if(!String.IsNullOrEmpty(book.Dir)) {
                string folder=Path.GetFullPath(book.Dir);
                if(!Directory.Exists(folder))throw new DirectoryNotFoundException("素材目录缺失，请先重连素材目录。");
                if(!folders.TryGetValue(folder,out relative)) {
                    relative="media/"+folders.Count;folders[folder]=relative;
                    var related=original.Books.Where(b=>!String.IsNullOrEmpty(b.Dir)&&String.Equals(Path.GetFullPath(b.Dir),folder,StringComparison.OrdinalIgnoreCase));
                    var ids=new HashSet<string>(related.SelectMany(b=>rows[b]).Select(p=>p.Id).Where(id=>!String.IsNullOrEmpty(id)));
                    foreach(var path in Importer.TransferFiles(folder,ids,token)) {
                        var name=relative+"/"+path.Substring(folder.TrimEnd(Path.DirectorySeparatorChar).Length+1).Replace(Path.DirectorySeparatorChar,'/');
                        Local(System.IO.Path.GetTempPath(),name);sources.Add(name,path);
                    }
                }
                book.Dir=relative;
            } else book.Dir="";
        }
        if(sources.Count>MaxFiles)throw new InvalidDataException("文件数量超过迁移包限制。");
        if(sources.Values.Any(path=>String.Equals(Path.GetFullPath(output),Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase)))
            throw new IOException("迁移包不能覆盖榜单或素材源文件。");
        string temp=output+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)) {
                long total=0;
                foreach(var pair in sources) {
                    token.ThrowIfCancellationRequested();progress("正在打包文件 "+(manifest.Files.Count+1)+" / "+sources.Count);
                    PlainFile(pair.Value);
                    using(var input=new FileStream(pair.Value,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                        total=checked(total+input.Length);if(total>MaxBytes)throw new InvalidDataException("迁移包数据超过 1 TB 限制。");
                        string hash=Digest(input,token);input.Position=0;
                        var entry=new TransferEntry{Path=pair.Key,Size=input.Length,Hash=hash};manifest.Files.Add(entry);
                        using(var dest=zip.CreateEntry(pair.Key,CompressionLevel.Fastest).Open())Copy(input,dest,entry.Size,token);
                    }
                }
                using(var writer=new StreamWriter(zip.CreateEntry("manifest.json").Open()))writer.Write(Json().Serialize(manifest));
            }
            token.ThrowIfCancellationRequested();
            if(File.Exists(output))File.Replace(temp,output,null);else File.Move(temp,output);
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
    static void Copy(Stream input,Stream output,long length,CancellationToken token) {
        byte[] buffer=new byte[131072];long count=0;int read;
        while((read=input.Read(buffer,0,buffer.Length))>0) {
            token.ThrowIfCancellationRequested();count=checked(count+read);
            if(count>length)throw new InvalidDataException("迁移包文件长度异常。");output.Write(buffer,0,read);
        }
        if(count!=length)throw new InvalidDataException("迁移包文件不完整。");
    }
    public static State Import(string package,string destination,CancellationToken token,Action<string> progress) {
        if(Directory.Exists(destination)||File.Exists(destination))throw new IOException("迁移目标目录必须是新目录。");
        Directory.CreateDirectory(destination);
        try {
            using(var stream=File.OpenRead(package))
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)) {
                if(zip.Entries.Count>MaxFiles+1)throw new InvalidDataException("迁移包文件数量异常。");
                var header=zip.GetEntry("manifest.json");
                if(header==null||header.Length>MaxManifest)throw new InvalidDataException("缺少迁移清单或清单过大。");
                string text;
                using(var data=new MemoryStream()) {
                    using(var input=header.Open())Copy(input,data,header.Length,token);
                    data.Position=0;using(var reader=new StreamReader(data))text=reader.ReadToEnd();
                }
        var manifest=Json().Deserialize<TransferManifest>(text);
                if(manifest==null||manifest.Format!="ShiguangWorkspace"||manifest.Version!=1||manifest.Files==null)
                    throw new InvalidDataException("不支持此迁移包格式或版本，请使用兼容版本的拾光。");
                CheckState(manifest.Library);
                var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
                foreach(var file in manifest.Files) {
                    if(file==null||file.Size<0||file.Hash==null||!System.Text.RegularExpressions.Regex.IsMatch(file.Hash,"^[0-9A-F]{64}$"))
                        throw new InvalidDataException("迁移包文件清单无效。");
                    Local(destination,file.Path);
                    if(!(file.Path.StartsWith("books/")||file.Path.StartsWith("media/"))||!names.Add(file.Path))
                        throw new InvalidDataException("迁移包包含重复或未允许的文件。");
                    total=checked(total+file.Size);if(total>MaxBytes)throw new InvalidDataException("迁移包数据超过 1 TB 限制。");
                }
                if(zip.Entries.Count!=names.Count+1||zip.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=zip.Entries.Count||
                    zip.Entries.Any(e=>e.FullName!="manifest.json"&&!names.Contains(e.FullName)))throw new InvalidDataException("迁移包文件与清单不一致。");
                foreach(var book in manifest.Library.Books) {
                    if(!names.Contains(book.File)||!book.File.StartsWith("books/"))throw new InvalidDataException("迁移包缺少榜单。");
                    if(book.Dir!=""&&!System.Text.RegularExpressions.Regex.IsMatch(book.Dir??"","^media/[0-9]+$"))throw new InvalidDataException("迁移包素材目录无效。");
                }
                int n=0;
                foreach(var file in manifest.Files) {
                    token.ThrowIfCancellationRequested();progress("正在恢复文件 "+(++n)+" / "+names.Count);
                    var entry=zip.GetEntry(file.Path);
                    if(entry==null||entry.Length!=file.Size)throw new InvalidDataException("迁移包文件缺失或长度不符。");
                    string target=Local(destination,file.Path);Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)) {
                        using(var input=entry.Open())Copy(input,output,file.Size,token);
                        output.Position=0;if(Digest(output,token)!=file.Hash)throw new InvalidDataException("迁移包校验失败，文件已损坏。");
                    }
                }
                foreach(var book in manifest.Library.Books) {
                    book.File=Local(destination,book.File);
                    if(book.Dir!="") {book.Dir=Local(destination,book.Dir);Directory.CreateDirectory(book.Dir);}
                    progress("正在验证榜单与素材…");
                    var data=Importer.Read(book.Dir,book.File,book.Sheet,token,false);
                    if(data.Unread>0)throw new InvalidDataException("迁移素材未能完整读取。");
                    book.Rows=data.Rows;book.Status=data.Summary;book.Sheet=data.Sheet;
                }
                token.ThrowIfCancellationRequested();return manifest.Library;
            }
        } catch {Directory.Delete(destination,true);throw;}
    }
}
