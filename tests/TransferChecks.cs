using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

partial class Viewer {
    void TransferChecks() {
        var token=CancellationToken.None;Action<string> progress=x=>{};
        string package=Path.Combine(Root,"transfer.sgpack"),target=Path.Combine(Root,"restored");
        s.Current=0;s.Dark=true;
        var post=s.Books[0].Rows[0];
        s.Marks[post.Id]=new Mark{Star=true,Note="迁移笔记",Tags="选题",Stage="待测试"};
        s.Searches.Add(new SavedScope{Name="迁移筛选",Books=s.Books.Select(b=>b.Key).ToList(),Rules=new Dictionary<string,string>(),Kind="全部类型",Hours=3});
        // 两工作表共用同一源表和素材目录，保留独立榜单标识。
        var first=s.Books[0];
        s.Books.Add(new Book{Name="共用来源",Key="shared-key",File=first.File,Dir=first.Dir,Sheet=first.Sheet,Rows=first.Rows});
        WorkspaceTransfer.Export(s,package,token,progress);
        string before=json.Serialize(s);
        var moved=new List<Tuple<string,string>>();
        try {
            // 让所有旧路径失效，确保恢复未偷偷依赖原设备文件。
            foreach(var path in s.Books.Select(b=>b.File).Concat(s.Books.Select(b=>b.Dir)).Distinct()) {
                var renamed=path+"-offline";
                if(Directory.Exists(path))Directory.Move(path,renamed);else File.Move(path,renamed);
                moved.Add(Tuple.Create(path,renamed));
            }
            var restored=WorkspaceTransfer.Import(package,target,token,progress);
            Check(restored.Books.Count==3&&restored.Books.Sum(b=>b.Rows.Count)==600,"transfer all books");
            Check(restored.Current==0&&restored.Dark&&restored.Marks[post.Id].Note=="迁移笔记"&&restored.Marks[post.Id].Stage=="待测试","transfer personal state");
            Check(restored.Searches[0].Books.SequenceEqual(s.Searches[0].Books)&&restored.Books[0].Key==first.Key,"transfer stable identity");
            Check(restored.Books[0].File==restored.Books[2].File&&restored.Books[0].Dir==restored.Books[2].Dir,"transfer shared files");
            for(int i=0;i<s.Books.Count;i++) {
                var old=s.Books[i];var next=restored.Books[i];
                Check(next.File.StartsWith(target)&&next.Rows.Sum(p=>p.Images.Count)==old.Rows.Sum(p=>p.Images.Count)&&
                    next.Rows.Count(p=>p.Video!="")==old.Rows.Count(p=>p.Video!="")&&
                    next.Rows[0].Get("本地文案")==old.Rows[0].Get("本地文案"),"transfer media and metadata "+i);
            }
            Check(before==json.Serialize(s),"transfer source unchanged");
        } finally {
            foreach(var pair in moved.AsEnumerable().Reverse()) {if(Directory.Exists(pair.Item2))Directory.Move(pair.Item2,pair.Item1);else File.Move(pair.Item2,pair.Item1);}
        }
        var empty=Path.Combine(Root,"empty.sgpack");WorkspaceTransfer.Export(new State{Current=-1},empty,token,progress);
        Check(WorkspaceTransfer.Import(empty,Path.Combine(Root,"empty-restored"),token,progress).Books.Count==0,"transfer empty library");
        var tableOnly=new State{Current=0,Books=new List<Book>{new Book{Name="仅表格",Key="table-only",File=first.File,Dir="",Sheet=first.Sheet}}};
        string tablePackage=Path.Combine(Root,"table-only.sgpack");WorkspaceTransfer.Export(tableOnly,tablePackage,token,progress);
        var tableResult=WorkspaceTransfer.Import(tablePackage,Path.Combine(Root,"table-restored"),token,progress);
        Check(tableResult.Books[0].Rows.Count==200&&tableResult.Books[0].Dir=="","transfer table only");
        try {WorkspaceTransfer.Import(package,target,token,progress);throw new Exception("existing accepted");}
        catch(IOException){Check(File.Exists(Path.Combine(target,"books","0.xlsx")),"transfer existing destination preserved");}
        var cancellation=new CancellationTokenSource();cancellation.Cancel();
        try {WorkspaceTransfer.Import(package,Path.Combine(Root,"cancelled"),cancellation.Token,progress);throw new Exception("cancel accepted");}
        catch(OperationCanceledException){Check(!Directory.Exists(Path.Combine(Root,"cancelled")),"transfer cancel cleanup");}
        Action<string,Action<ZipArchive>> invalid=(label,mutate)=>{
            string bad=Path.Combine(Root,label+".sgpack"),dest=Path.Combine(Root,label);File.Copy(package,bad);
            using(var zip=ZipFile.Open(bad,ZipArchiveMode.Update))mutate(zip);
            bool rejected=false;try{WorkspaceTransfer.Import(bad,dest,token,progress);}catch(InvalidDataException){rejected=true;}
            Check(rejected&&!Directory.Exists(dest),"transfer reject "+label);
        };
        invalid("corrupt",zip=>{var entry=zip.Entries.First(e=>e.FullName.StartsWith("media/"));var name=entry.FullName;long length=entry.Length;entry.Delete();
            using(var stream=zip.CreateEntry(name).Open()){byte[] zeros=new byte[length];stream.Write(zeros,0,zeros.Length);}});
        invalid("duplicate",zip=>{using(var stream=zip.CreateEntry("manifest.json").Open())stream.WriteByte(0);});
        invalid("traversal",zip=>{var entry=zip.GetEntry("manifest.json");TransferManifest data;
            using(var reader=new StreamReader(entry.Open()))data=json.Deserialize<TransferManifest>(reader.ReadToEnd());entry.Delete();
            data.Files[0].Path="../escape.xlsx";using(var writer=new StreamWriter(zip.CreateEntry("manifest.json").Open()))writer.Write(json.Serialize(data));});
        invalid("future",zip=>{var entry=zip.GetEntry("manifest.json");TransferManifest data;
            using(var reader=new StreamReader(entry.Open()))data=json.Deserialize<TransferManifest>(reader.ReadToEnd());entry.Delete();data.Version=999;
            using(var writer=new StreamWriter(zip.CreateEntry("manifest.json").Open()))writer.Write(json.Serialize(data));});
        string preserved=Path.Combine(Root,"preserved.sgpack");File.WriteAllText(preserved,"original");
        var missing=new State{Current=0,Books=new List<Book>{new Book{Name="missing",Key="missing",File=Path.Combine(Root,"not-there.xlsx")}}};
        try{WorkspaceTransfer.Export(missing,preserved,token,progress);throw new Exception("missing accepted");}
        catch(IOException){Check(File.ReadAllText(preserved)=="original","transfer failure preserves output");}
        Console.WriteLine("transfer: all checks passed");
    }
}
