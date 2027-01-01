namespace CakePet.Core;

// Resource operations (rename, delete, import) change files before the manifest is saved.
// Keep all of them private to a role editing session until the user chooses a destination.
public sealed class PackageDraft : IDisposable
{
    private readonly string source;
    private Dictionary<string,(long Length,long Modified)> baseline;
    public string Root {get;private set;}
    public bool InMemory=>Root==source;

    public PackageDraft(string source,bool lazy=false)
    {
        this.source=Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        baseline=Inventory(this.source);
        Root=this.source;
        if(!lazy)Materialize();
    }
    private void CheckSource()
    {
        var current=Inventory(source);
        if(current.Count!=baseline.Count||baseline.Any(p=>!current.TryGetValue(p.Key,out var v)||v!=p.Value))
            throw new IOException("素材包已在其他位置更改，请重新打开或另存为新素材包。");
    }
    public void Materialize()
    {
        if(!InMemory)return;
        CheckSource();
        var temp=Directory.CreateTempSubdirectory("CakePet-editor-").FullName;
        try{CopyFiles(source,temp,baseline.Keys);Root=temp;}
        catch{Remove(temp);throw;}
    }
    // Configuration-only edits never need a duplicate of the rig or user artwork.
    public void PublishManifest(string json)
    {
        if(!InMemory)throw new InvalidOperationException();
        CheckSource();
        var preview=RolePackage.FromDraft(source,json,File.Exists);
        if(preview.PlayableModes.Count==0)throw new InvalidDataException("素材包没有可用动画。");
        var manifest=Path.Combine(source,"modes.jsonc");
        var temp=manifest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temp,json);
            File.Move(temp,manifest,true);
            var info=new FileInfo(manifest);
            baseline["modes.jsonc"]=(info.Length,info.LastWriteTimeUtc.Ticks);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }

    private static Dictionary<string,(long,long)> Inventory(string root)
    {
        var files=new Dictionary<string,(long,long)>(StringComparer.Ordinal);
        void Visit(DirectoryInfo dir)
        {
            if(dir.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("素材包内不能包含链接目录。");
            foreach(var item in dir.EnumerateFileSystemInfos())
            {
                if(item.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("素材包内不能包含链接。");
                if(item is DirectoryInfo folder)
                {
                    files.Add(Path.GetRelativePath(root,folder.FullName)+Path.DirectorySeparatorChar,(-1,0));
                    Visit(folder);
                }
                else if(item is FileInfo file)files.Add(Path.GetRelativePath(root,file.FullName),(file.Length,file.LastWriteTimeUtc.Ticks));
            }
        }
        Visit(new DirectoryInfo(root));
        return files;
    }

    private static void CopyFiles(string from,string to,IEnumerable<string> paths)
    {
        foreach(var path in paths)
        {
            var dest=Path.Combine(to,path);
            if(Path.EndsInDirectorySeparator(path)){Directory.CreateDirectory(dest);continue;}
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(Path.Combine(from,path),dest);
        }
    }

    public void Overwrite()
    {
        if(InMemory)throw new InvalidOperationException();
        var next=source+".pending-"+Guid.NewGuid().ToString("N");
        var backup=source+".previous-"+Guid.NewGuid().ToString("N");
        try
        {
            CopyFiles(Root,next,Inventory(Root).Keys);
            RolePackage.Load(next);
            var incoming=Inventory(next);
            var current=Inventory(source);
            if(current.Count!=baseline.Count||baseline.Any(pair=>!current.TryGetValue(pair.Key,out var value)||value!=pair.Value))
                throw new IOException("素材包已在其他位置更改，请重新打开或另存为新素材包。");
            Directory.Move(source,backup);
            try { Directory.Move(next,source); }
            catch { Directory.Move(backup,source);throw; }
            baseline=incoming;
            Remove(backup);
        }
        finally { Remove(next); }
    }

    private static void Remove(string path)
    {
        try { if(Directory.Exists(path))Directory.Delete(path,true); }
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public void Dispose(){if(!InMemory)Remove(Root);}
}
