namespace CakePet.Core;

// Resource operations (rename, delete, import) change files before the manifest is saved.
// Keep all of them private to a role editing session until the user chooses a destination.
public sealed class PackageDraft : IDisposable
{
    private readonly string source;
    private Dictionary<string,(long Length,long Modified)> baseline;
    public string Root {get;}

    public PackageDraft(string source)
    {
        this.source=Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        baseline=Inventory(this.source);
        Root=Directory.CreateTempSubdirectory("CakePet-editor-").FullName;
        try { CopyFiles(this.source,Root,baseline.Keys); }
        catch { Dispose();throw; }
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
    public void Dispose()=>Remove(Root);
}
