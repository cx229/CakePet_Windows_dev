using System.IO;
using CakePet.Core;
namespace CakePet.Windows;

internal sealed partial class CatalogStorage
{
    private readonly string root;
    public string FilePath=>Path.Combine(root,"catalog.json");
    public RoleCatalog Catalog {get;private set;}
    private readonly bool remote;
    private string baseline="";
    internal long Revision {get;private set;}
#if !NATIVE_HOST
    internal bool AsyncSaveInFlight {get;set;}
#endif
    public CatalogStorage(string bundled,bool remote=false,string? dataRoot=null,string? initialCatalog=null)
    {
        root=dataRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CakePet");
        this.remote=remote;
        Catalog=remote?RoleCatalog.Parse(initialCatalog??throw new ArgumentNullException(nameof(initialCatalog))):RoleCatalog.Load(FilePath);
        baseline=System.Text.Json.JsonSerializer.Serialize(Catalog,CoreJson.Default.RoleCatalog);
        if(remote)return;
        var rig=Path.GetFullPath(Path.Combine(bundled,"..","baishu-rig"));
        var bundledManifest=new Lazy<System.Text.Json.Nodes.JsonObject>(()=>ArchiveIO.Read(Path.Combine(rig,"modes.jsonc")));
        if(!remote&&File.Exists(Path.Combine(rig,"modes.jsonc")))
            foreach(var entry in Catalog.Packs)
                try{
                    var path=Resolve(entry);
                    var manifest=Path.Combine(path,"modes.jsonc");
                    var local=ArchiveIO.Read(manifest);
                    if(local["version"]?.ToString()!=RolePackage.ContractVersion)PresetUpgrade.Run(path,rig);
                    else if(entry.Builtin!=null){
                        bool changed=PresetUpgrade.RepairWindowsClicks(local,bundledManifest.Value);
                        if(PresetUpgrade.AddLedgePoses(path,local,rig,bundledManifest.Value)||changed)
                            ArchiveIO.Write(manifest,local.ToJsonString(ArchiveIO.Options));
                    }
                }
                catch(Exception ex){System.Diagnostics.Trace.TraceWarning("保留原素材包："+ex.Message);}
        if(!File.Exists(FilePath)&&Catalog.Packs.Count==0)
        {
            var source=File.Exists(Path.Combine(rig,"modes.jsonc"))?rig:bundled;
            if(!File.Exists(Path.Combine(source,"modes.jsonc")))return;
            var p=Import(source,source==rig);var role=Catalog.AddRole(p.Id,p.Name,"");
            var profiles=RolePackage.Load(Resolve(p)).Profiles;
            Catalog.Update(role with{Settings=profiles.Switch(role.Settings,profiles.DefaultId)});Save();
        }
        else if(Catalog.Packs.Count>0&&!Catalog.Packs.Any(p=>p.Builtin=="白酥"))
        {
            // Older installs have no origin tag. Recognize only an exact, unedited first pack.
            var first=Catalog.Packs[0];
            if(Catalog.Roles.FirstOrDefault()?.PackId==first.Id&&SameStock(first,rig))
                Catalog.Packs[0]=first with{Builtin="白酥"};
        }
    }
    private bool SameStock(PackEntry entry,string rig)
    {
        try
        {
            foreach(string file in new[]{"modes.jsonc","skeletal/baisu.cp3d.json"})
            {
                var original=new FileInfo(Path.Combine(rig,file));
                var copy=new FileInfo(Path.Combine(Resolve(entry),file));
                if(!original.Exists||!copy.Exists||original.Length!=copy.Length||original.Length>2*1024*1024||
                    !File.ReadAllBytes(original.FullName).AsSpan().SequenceEqual(File.ReadAllBytes(copy.FullName)))return false;
            }
            return true;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException){return false;}
    }
    public void Save()=>Commit(Catalog);
#if !NATIVE_HOST
    internal HostRequest CaptureSave()=>new("save-catalog",Baseline:baseline,Catalog:System.Text.Json.JsonSerializer.Serialize(Catalog,CoreJson.Default.RoleCatalog));
    internal bool CompleteSave(HostRequest request,HostReply reply)
    {
        string desired=request.Catalog??throw new InvalidDataException();
        string live=reply.Catalog??throw new IOException("缺少配置保存结果。");
        string current=System.Text.Json.JsonSerializer.Serialize(Catalog,CoreJson.Default.RoleCatalog);
        if(current==desired){Adopt(live);return false;}
        // Rebase only the edits made after the request was captured, onto the confirmed host state.
        var merged=CatalogMerge.Merge(desired,current,live);
        Catalog=merged;baseline=System.Text.Json.JsonSerializer.Serialize(RoleCatalog.Parse(live),CoreJson.Default.RoleCatalog);Revision++;
        return System.Text.Json.JsonSerializer.Serialize(merged,CoreJson.Default.RoleCatalog)!=baseline;
    }
    internal void Rebase(string live)
    {
        string desired=System.Text.Json.JsonSerializer.Serialize(Catalog,CoreJson.Default.RoleCatalog);
        Catalog=CatalogMerge.Merge(baseline,desired,live);
        baseline=System.Text.Json.JsonSerializer.Serialize(RoleCatalog.Parse(live),CoreJson.Default.RoleCatalog);Revision++;
    }
#endif
    public void Commit(RoleCatalog value)
    {
#if !NATIVE_HOST
        if(AsyncSaveInFlight)throw new InvalidOperationException("设置正在保存，请稍后重试。");
#endif
        Revision++;
        if(!remote){value.Save(FilePath);Catalog=value;return;}
        var result=HostConnection.Call(new("save-catalog",Baseline:baseline,Catalog:System.Text.Json.JsonSerializer.Serialize(value,CoreJson.Default.RoleCatalog)));
        Adopt(result.Catalog??throw new IOException("Missing catalog"));
    }
    internal bool AdoptIfChanged(string json){if(json==baseline)return false;Adopt(json);return true;}
    public void Adopt(string json){if(json==baseline&&System.Text.Json.JsonSerializer.Serialize(Catalog,CoreJson.Default.RoleCatalog)==baseline)return;Catalog=RoleCatalog.Parse(json);baseline=System.Text.Json.JsonSerializer.Serialize(Catalog,CoreJson.Default.RoleCatalog);Revision++;}
    public void Reload()=>Adopt(remote?HostConnection.Call(new("snapshot")).Catalog??throw new IOException("Missing catalog"):File.ReadAllText(FilePath));
    internal string LookFolder(Guid id)=>Path.Combine(root,"role-assets",id.ToString("N"));
    internal string? Extras(RoleEntry r)=>r.LookAssets is Guid id?LookFolder(id):null;
    public string Resolve(PackEntry p){if(!Guid.TryParseExact(p.Directory,"N",out _))throw new InvalidDataException("Invalid package directory.");return Path.Combine(root,"packs",p.Directory);}
    private PackEntry? ExistingPackage(string source,PackEntry[] entries)
    {
        var manifest=Path.Combine(source,"modes.jsonc");
        if(!File.Exists(manifest))return null;
        foreach(var entry in entries)
            if(PackageAssets.Identical(source,Resolve(entry)))return entry;
        return null;
    }
    public PackEntry Import(string source)=>ExistingPackage(source,Catalog.Packs.ToArray())??Import(source,false);
    private PackEntry Import(string source,bool stock)
    {
#if !NATIVE_HOST
        if(AsyncSaveInFlight)throw new InvalidOperationException("设置正在保存，请稍后重试。");
#endif
        var pack=RolePackage.Load(source,GdiImageCache.IsReadable);
        var id=Guid.NewGuid();var dest=Path.Combine(root,"packs",id.ToString("N"));
        Directory.CreateDirectory(dest);
        var entry=new PackEntry(id,pack.Name,id.ToString("N")){Builtin=stock?"白酥":null};
        bool uncertain=false;
        try
        {
            if(stock)CatTemplates.CopyPreset(source,dest,"白酥");else Copy(source,dest);
            RolePackage.Load(dest);
            if(!remote)
            {
                Catalog.Packs.Add(entry);
                try{Save();}catch{Catalog.Packs.Remove(entry);throw;}
                return entry;
            }
            Revision++;
            // A retry uses exactly the same ID. A delayed first request cannot create a duplicate.
            var request=new HostRequest("register-pack",Pack:entry);
            for(int attempt=0;attempt<2;attempt++)
            {
                try
                {
                    var result=HostConnection.Call(request);
                    uncertain=true;
                    Adopt(result.Catalog??throw new IOException("缺少素材包注册结果。"));
                    if(!Catalog.Packs.Contains(entry))throw new IOException("素材包注册结果未确认。");
                    return entry;
                }
                catch(HostRejectedException) when(!uncertain){throw;}
                catch(Exception e)
                {
                    uncertain=true;
                    if(attempt==0)continue;
                    // The host may have committed before its reply was lost.
                    try{Reload();if(Catalog.Packs.Contains(entry))return entry;}catch(Exception){}
                    throw new IOException("素材包已复制，但常驻进程尚未确认导入。资源已保留，请重新打开设置查看素材包列表，避免重复导入。",e);
                }
            }
            throw new InvalidOperationException("素材包注册未完成。");
        }
        catch
        {
            if(!uncertain&&Directory.Exists(dest))Directory.Delete(dest,true);
            throw;
        }
    }
#if !NATIVE_HOST
    internal async Task<PackEntry> ImportAsync(string source,string? name=null,string? preset=null,Guid? roleId=null,bool builtin=false,string? shortName=null,string? defaultProfile=null)
    {
        if(name==null&&preset==null&&roleId==null&&shortName==null&&defaultProfile==null){
            var entries=Catalog.Packs.ToArray();
            var existing=await Task.Run(()=>ExistingPackage(source,entries));
            if(existing!=null&&Catalog.Packs.Contains(existing))return existing;
        }
        var entry=await Task.Run(()=>PrepareImport(source,name,preset,builtin,shortName,defaultProfile));
        bool uncertain=false;
        try
        {
            bool Confirmed(string json)
            {
                var snapshot=RoleCatalog.Parse(json);
                return snapshot.Packs.Contains(entry)&&(roleId==null||snapshot.Roles.Any(r=>r.Id==roleId&&r.PackId==entry.Id));
            }
            var request=new HostRequest("register-pack",roleId,Pack:entry);
            for(int attempt=0;attempt<2;attempt++)
            {
                try
                {
                    var result=await HostConnection.CallAsync(request);
                    uncertain=true;
                    var live=result.Catalog??throw new IOException("缺少素材包注册结果。");
                    if(!Confirmed(live))throw new IOException("素材包注册结果未确认。");
                    Rebase(live);return entry;
                }
                catch(HostRejectedException) when(!uncertain){throw;}
                catch(Exception e)
                {
                    uncertain=true;if(attempt==0)continue;
                    try
                    {
                        var snapshot=await HostConnection.CallAsync(new("snapshot"));
                        var live=snapshot.Catalog??throw new IOException();
                        if(Confirmed(live)){Rebase(live);return entry;}
                    }catch(Exception){}
                    throw new IOException("素材包已复制，但导入尚未确认，资源已保留。",e);
                }
            }
            throw new InvalidOperationException("素材包注册未完成。");
        }
        catch{if(!uncertain&&Directory.Exists(Resolve(entry)))Directory.Delete(Resolve(entry),true);throw;}
    }
    internal bool IsSoftwareBackup(string archive)
    {
        using var zip=System.IO.Compression.ZipFile.OpenRead(archive);
        var manifest=zip.Entries.FirstOrDefault(e=>e.FullName.Replace('\\','/')=="manifest.json");
        if(manifest==null)return false;
        if(manifest.Length>1024*1024)throw new InvalidDataException("备份清单过大。");
        using var stream=manifest.Open();using var reader=new StreamReader(stream);
        return System.Text.Json.Nodes.JsonNode.Parse(reader.ReadToEnd())?["type"]?.GetValue<string>()=="cakepet-backup";
    }
    internal async Task<PackEntry> ImportPackZipAsync(string archive)
    {
        var stage=Stage();
        try
        {
            var source=await Task.Run(()=>{
                ArchiveIO.Extract(archive,stage);
                var candidates=Directory.EnumerateFiles(stage,"modes.jsonc",SearchOption.AllDirectories).ToArray();
                if(candidates.Length!=1)throw new InvalidDataException("ZIP 必须包含一个素材包。");
                return Path.GetDirectoryName(candidates[0])!;
            });
            return await ImportAsync(source);
        }
        finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
    private PackEntry PrepareImport(string source,string? name,string? preset,bool builtin,string? shortName,string? defaultProfile)
    {
        var pack=RolePackage.Load(source,GdiImageCache.IsReadable);
        var id=Guid.NewGuid();var entry=new PackEntry(id,name??pack.Name,id.ToString("N")){Builtin=builtin?preset:null};var dest=Resolve(entry);
        Directory.CreateDirectory(dest);
        try
        {
            if(preset!=null)CatTemplates.CopyPreset(source,dest,preset,name,GdiImageCache.IsReadable);
            else
            {
                Copy(source,dest);
                if(name!=null)
                {
                    var editor=new PackageEditor(dest);
                    editor.Document["name"]=name;
                    editor.Save(GdiImageCache.IsReadable);
                }
            }
            if(defaultProfile!=null&&pack.Profiles.Find(defaultProfile)!=null){
                var draft=new PackageEditor(dest);
                if(draft.Document["behavior"] is System.Text.Json.Nodes.JsonObject schema){
                    schema["default"]=defaultProfile;draft.Save(GdiImageCache.IsReadable);
                }
            }
            if(shortName!=null)
            {
                var fields=new PackageEditor(dest);
                fields.Document["shortName"]=shortName.Trim();
                fields.Save(GdiImageCache.IsReadable);
            }
            RolePackage.Load(dest);
            return entry;
        }
        catch{if(Directory.Exists(dest))Directory.Delete(dest,true);throw;}
    }
#endif
    private static void Copy(string source,string dest)
    {
        if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)throw new IOException("不支持链接目录");
        foreach(var file in Directory.EnumerateFiles(source))
        {
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException("不支持链接文件");
            File.Copy(file,Path.Combine(dest,Path.GetFileName(file)));
        }
        foreach(var folder in Directory.EnumerateDirectories(source))
        {
            if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("不支持链接目录");
            var child=Path.Combine(dest,Path.GetFileName(folder));Directory.CreateDirectory(child);Copy(folder,child);
        }
    }
    public void RemovePack(PackEntry entry)
    {
        var roles=Catalog.Roles.ToArray();var packs=Catalog.Packs.ToArray();
        Catalog.Roles.RemoveAll(r=>r.PackId==entry.Id);Catalog.Packs.Remove(entry);try{Save();}catch{Catalog.Roles.Clear();Catalog.Roles.AddRange(roles);Catalog.Packs.Clear();Catalog.Packs.AddRange(packs);throw;}
        var path=Resolve(entry);if(Directory.Exists(path))Directory.Delete(path,true);
    }
}
