using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
internal static class Updates {
    public const string Repo="https://github.com/bosstier1/guidebook14app";
    const string Endpoint="https://api.github.com/repos/bosstier1/guidebook14app/releases/latest";
    const string Archive="GuideBook14-win-x64.zip";
    public sealed class Release {
        public string tag_name {get;set;}
        public bool draft {get;set;}
        public bool prerelease {get;set;}
        public Asset[] assets {get;set;}
        public Asset Package {get;set;}
    }
    public sealed class Asset {
        public string name {get;set;}
        public string digest {get;set;}
        public string browser_download_url {get;set;}
        public long size {get;set;}
    }
    static HttpClient Client(int seconds){
        var client=new HttpClient{Timeout=TimeSpan.FromSeconds(seconds)};
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GuideBook14/4.0");
        return client;
    }
    public static async Task<Release> Latest(){
        using(var http=Client(15)){
            http.MaxResponseContentBufferSize=2*1024*1024;
            http.DefaultRequestHeaders.CacheControl=new System.Net.Http.Headers.CacheControlHeaderValue { NoCache=true, NoStore=true };
            string json;
            using(var response=await http.GetAsync(Endpoint)){
                var code=(int)response.StatusCode;
                if(code==404)throw new InvalidDataException("Публичного релиза приложения пока нет.");
                if(code==403||code==429)throw new InvalidDataException("GitHub ограничил запросы. Попробуйте позже.");
                response.EnsureSuccessStatusCode();
                json=await response.Content.ReadAsStringAsync();
            }
            var release=new JavaScriptSerializer().Deserialize<Release>(json);
            if(release==null||release.prerelease||release.draft||release.assets==null)
                throw new InvalidDataException("Релиз не подходит для обновления.");
            if(release.tag_name=="app"&&release.assets.Length==0)
                throw new InvalidDataException("Пока нет релиза с пакетом обновления. Проверка повторится автоматически.");
            var a=release.assets.SingleOrDefault(x=>x.name==Archive);
            if(!Regex.IsMatch(release.tag_name??"",@"\Av[0-9]+\.[0-9]+\.[0-9]+\z")||a==null||
                a.browser_download_url!=Repo+"/releases/download/"+release.tag_name+"/"+Archive||
                !Regex.IsMatch(a.digest??"",@"\Asha256:[0-9a-f]{64}\z")||a.size<1||a.size>400L*1024*1024)
                throw new InvalidDataException("В релизе не найден GuideBook14-win-x64.zip с SHA-256.");
            release.Package=a;return release;
        }
    }
    public static async Task Stage(Release release){
        var a=release.Package;
        string dir=Path.Combine(Directory.GetParent(System.Windows.Forms.Application.StartupPath).FullName,".gb-next-"+Process.GetCurrentProcess().Id);
        if(Directory.Exists(dir))throw new IOException("Папка обновления уже занята.");
        Directory.CreateDirectory(dir);
        try{
            using(var file=new FileStream(Path.Combine(dir,"download.tmp"),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,81920,FileOptions.DeleteOnClose|FileOptions.Asynchronous))
            using(var client=Client(600))
            using(var cancel=new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(10)))
            using(var response=await client.GetAsync(a.browser_download_url,HttpCompletionOption.ResponseHeadersRead,cancel.Token)){
                response.EnsureSuccessStatusCode();
                if(response.RequestMessage.RequestUri.Scheme!="https")throw new InvalidDataException();
                using(var stream=await response.Content.ReadAsStreamAsync()){
                    var buffer=new byte[81920];int n;
                    while((n=await stream.ReadAsync(buffer,0,buffer.Length,cancel.Token))>0){
                        if(file.Length+n>a.size)throw new InvalidDataException();
                        await file.WriteAsync(buffer,0,n,cancel.Token);
                    }
                }
                if(file.Length!=a.size)throw new InvalidDataException("Архив загружен не полностью.");
                await Task.Run(()=>{
                    file.Position=0;
                    using(var sha=SHA256.Create()){
                        var digest=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
                        if("sha256:"+digest!=a.digest)throw new InvalidDataException("Контрольная сумма не совпадает.");
                    }
                    file.Position=0;
                    using(var zip=new ZipArchive(file,ZipArchiveMode.Read,true)){
                        long total=0;
                        if(zip.Entries.Count>10000)throw new InvalidDataException();
                        foreach(var entry in zip.Entries){
                            var key=entry.FullName.Replace('\\','/');
                            if(!key.StartsWith("Application/",StringComparison.Ordinal)||key.EndsWith("/"))continue;
                            var part=key.Substring("Application/".Length);
                            if(part.Contains(":")||part.Split('/').Any(x=>x==""||x=="."||x==".."||x.EndsWith(" ")||x.EndsWith(".")))throw new InvalidDataException();
                            var path=Path.GetFullPath(Path.Combine(dir,part));
                            if(!path.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||entry.Length>800L*1024*1024-total)throw new InvalidDataException();
                            total+=entry.Length;Directory.CreateDirectory(Path.GetDirectoryName(path));
                            using(var input=entry.Open())using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))input.CopyTo(output);
                        }
                    }
                    foreach(var item in new[]{"www/index.html","www/guide.js","www/content.js","www/catalog.js","www/config.js","www/bridge.js","www/bridge.css","www/guide.css","www/preferences.js","www/crew.css","www/scenes.js","www/feast.js","www/assets/guide.svg","www/assets/crew/avava.png","Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.WinForms.dll","WebView2Loader.dll"})
                        if(!File.Exists(Path.Combine(dir,item)))throw new InvalidDataException("Неполный комплект файлов.");
                    if("v"+AssemblyName.GetAssemblyName(Path.Combine(dir,"GuideBook14.Desktop.exe")).Version.ToString(3)!=release.tag_name)
                        throw new InvalidDataException("Версия приложения отличается от тега.");
                });
            }
        } catch {Directory.Delete(dir,true);throw;}
    }
}
