using Microsoft.Win32;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace CakePet.Windows;

internal sealed record RuntimeGuide(string Title,string Detail,string Status,string? Primary=null,float Progress=0)
{
    internal static readonly RuntimeGuide Missing=new("需要 .NET 10 桌面运行时",
        "设置和形象编辑需安装「.NET 桌面运行时」Windows x64。",
        "免费共享组件，通常只需安装一次，无需 SDK。","下载并安装");
    internal static readonly RuntimeGuide Incomplete=new("设置组件无法启动",
        "请确认已完整解压 CakePet 轻量版。","请保留 settings 目录及其中的文件。","重新检测");
}

internal static class DesktopRuntime
{
    // The launcher and installer are native. Never require the CLR to show this guide.
    internal static bool Installed()
    {
        string? registered=null;
        try
        {
            using var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry32);
            using var key=machine.OpenSubKey(@"SOFTWARE\dotnet\Setup\InstalledVersions\x64");
            registered=key?.GetValue("InstallLocation") as string;
        }
        catch(Exception e) when(e is UnauthorizedAccessException or IOException or System.Security.SecurityException){}
        foreach(var root in new[]{Environment.GetEnvironmentVariable("DOTNET_ROOT_X64"),
            Environment.GetEnvironmentVariable("DOTNET_ROOT"),registered,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"dotnet")})
            if(!string.IsNullOrEmpty(root)&&HasDesktop(root))return true;
        return false;
    }

    internal static bool HasDesktop(string root)
    {
        bool Contains(string component,string file,bool host=false)
        {
            string path=Path.Combine(root,component);
            return Directory.Exists(path)&&Directory.EnumerateDirectories(path).Any(dir=>
                Version.TryParse(Path.GetFileName(dir),out var v)&&(host?v.Major>=10:v.Major==10&&v.Minor==0)
                &&File.Exists(Path.Combine(dir,file)));
        }
        try{return Contains("host/fxr","hostfxr.dll",true)&&Contains("shared/Microsoft.NETCore.App","coreclr.dll")
            &&Contains("shared/Microsoft.WindowsDesktop.App","PresentationFramework.dll");}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){return false;}
    }

    internal static bool MissingFramework(int code)=>(uint)code is 0x80008083 or 0x80008096 or 0x80008085 or 0x8000809c;

    private const string Feed="https://builds.dotnet.microsoft.com/dotnet/";
    internal static (string Url,string Digest) Installer(JsonElement index)
    {
        var version=index.GetProperty("latest-runtime").GetString();
        if(!Version.TryParse(version,out var v)||v.Major!=10||v.Minor!=0)throw new InvalidDataException();
        var release=index.GetProperty("releases").EnumerateArray().First(x=>x.GetProperty("release-version").GetString()==version);
        var file=release.GetProperty("windowsdesktop").GetProperty("files").EnumerateArray().Single(x=>
            x.GetProperty("rid").GetString()=="win-x64"&&x.GetProperty("name").GetString()=="windowsdesktop-runtime-win-x64.exe");
        var url=Feed+$"WindowsDesktop/{version}/windowsdesktop-runtime-{version}-win-x64.exe";
        if(file.GetProperty("url").GetString()!=url)throw new InvalidDataException();
        return (url,file.GetProperty("hash").GetString()!);
    }

    internal static async Task<int> Install(Action<RuntimeGuide> update,CancellationToken token)
    {
        var folder=Directory.CreateTempSubdirectory("CakePet-runtime-");
        try
        {
            using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(40)};
            using var index=JsonDocument.Parse(await client.GetByteArrayAsync(Feed+"release-metadata/10.0/releases.json",token));
            var (url,digest)=Installer(index.RootElement);
            var path=Path.Combine(folder.FullName,Path.GetFileName(url));
            using var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token);
            response.EnsureSuccessStatusCode();
            var size=response.Content.Headers.ContentLength;
            using(var input=await response.Content.ReadAsStreamAsync(token))
            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                var buffer=new byte[81920];long count=0;
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
                while(true)
                {
                    deadline.CancelAfter(TimeSpan.FromSeconds(45));
                    int n=await input.ReadAsync(buffer,deadline.Token);
                    if(n==0)break;
                    output.Write(buffer,0,n);count+=n;
                    if(count>160L*1024*1024)throw new InvalidDataException();
                    var status=size>0?$"{count/1048576d:F1} / {size.Value/1048576d:F1} MB":$"已下载 {count/1048576d:F1} MB";
                    update(new("正在下载 .NET 10 桌面运行时","来源：Microsoft · Windows x64",status,null,size>0?(float)count/size.Value:0));
                }
            }
            using var verified=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(!Convert.ToHexString(SHA512.HashData(verified)).Equals(digest,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("安装包校验失败");
            token.ThrowIfCancellationRequested();
            update(new("请完成微软安装向导","安装包校验通过，请按向导提示操作。","完成后将自动重新检测并打开设置。",null,1));
            using var process=Process.Start(new ProcessStartInfo(path,"/norestart"){UseShellExecute=true})
                ??throw new IOException("无法打开安装程序");
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        finally{try{folder.Delete(true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
