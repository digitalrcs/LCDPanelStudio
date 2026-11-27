using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Panel.Desktop;

static class DownloadChecks
{
    public static void Run(Action<string,Action> check,Action<bool,string> assert)
    {
        void Reject(Action action) {try {action();}catch(InvalidDataException){return;}throw new Exception("Expected download validation failure");}
        check("stable version ordering and prerelease exclusion",()=> {
            assert(ReleaseService.ParseStableVersion("v0.10.0")>ReleaseService.ParseStableVersion("v0.9.0"),"Version comparison is numeric");
            foreach(var value in new[]{"artwork-v1","v1.0.0-beta","garbage","v1.0","v1.0.0.9"})assert(ReleaseService.ParseStableVersion(value)==null,"Reject nonstable version "+value);
            assert(ReleaseService.ParseStableVersion("v0.4.0")==new Version(0,4,0,0),"Normalize assembly version");
        });
        check("release metadata accepts only the expected verified installer",()=> {
            string Json(string url,string digest,bool prerelease=false)=>JsonSerializer.Serialize(new {tag_name="v0.4.0",draft=false,prerelease,assets=new[]{new {name="LCDPanelStudio-Setup-0.4.0.exe",browser_download_url=url,size=123,digest}}});
            string url="https://github.com/digitalrcs/LCDPanelStudio/releases/download/v0.4.0/LCDPanelStudio-Setup-0.4.0.exe",digest="sha256:"+new string('a',64);
            assert(ReleaseService.ParseRelease(Json(url,digest)).Installer.Size==123,"Read release asset");
            Reject(()=>ReleaseService.ParseRelease(Json(url.Replace("https:","http:"),digest)));
            Reject(()=>ReleaseService.ParseRelease(Json(url.Replace("digitalrcs/","someoneelse/"),digest)));
            Reject(()=>ReleaseService.ParseRelease(Json(url,"")));
            Reject(()=>ReleaseService.ParseRelease(Json(url,digest,true)));
        });
        check("artwork installs atomically and rejects unsafe or corrupt packs",()=> {
            string root=Path.Combine(Path.GetTempPath(),"PanelPackTest-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            try {
                string library=Path.Combine(root,"Library"),zip=Path.Combine(root,"pack.zip");Directory.CreateDirectory(library);
                File.WriteAllText(Path.Combine(library,"user-work.txt"),"keep");
                byte[] pixels=[1,2,3];string hash=Convert.ToHexString(SHA256.HashData(pixels));
                void Create(string fileName="one.gif",string? checksum=null) {
                    using var file=File.Create(zip);using var archive=new ZipArchive(file,ZipArchiveMode.Create);
                    using(var stream=archive.CreateEntry(fileName).Open())stream.Write(pixels);
                    using(var stream=archive.CreateEntry("thumb.png").Open())stream.Write(pixels);
                    using var writer=new StreamWriter(archive.CreateEntry("manifest.json").Open());writer.Write(JsonSerializer.Serialize(new[]{new LibraryAsset {Id=1,File=fileName,Thumbnail="thumb.png",Width=96,Height=20,Frames=2,Sha256=checksum??hash,ThumbnailSha256=hash}}));
                }
                Create();assert(ArtworkPack.Install(zip,library)==1,"Install valid pack");string pointer=File.ReadAllText(Path.Combine(library,"active-pack.txt"));
                assert(File.ReadAllText(Path.Combine(library,"user-work.txt"))=="keep","Preserve existing data");
                Create(checksum:new string('0',64));Reject(()=>ArtworkPack.Install(zip,library));
                assert(File.ReadAllText(Path.Combine(library,"active-pack.txt"))==pointer,"Keep previous pack on corruption");
                Create("../outside.gif");Reject(()=>ArtworkPack.Install(zip,library));assert(!File.Exists(Path.Combine(root,"outside.gif")),"Reject traversal");
                Create();using var cts=new CancellationTokenSource();cts.Cancel();try {ArtworkPack.Install(zip,library,cts.Token);throw new Exception("Expected cancellation");}catch(OperationCanceledException){}
                assert(File.ReadAllText(Path.Combine(library,"active-pack.txt"))==pointer,"Keep previous pack on cancellation");
            } finally {Directory.Delete(root,true);}
        });
    }
}
