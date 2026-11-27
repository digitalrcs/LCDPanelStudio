using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Panel.Desktop;
public sealed record ReleaseAsset(string Name,string Url,long Size,string Sha256);
public sealed record AppRelease(Version Version,string Tag,ReleaseAsset Installer);
public static class ReleaseService
{
    public const string Repository="https://github.com/digitalrcs/LCDPanelStudio";
    const string Api="https://api.github.com/repos/digitalrcs/LCDPanelStudio/releases/";
    static readonly HttpClient Http=CreateClient();
    static HttpClient CreateClient() {var client=new HttpClient {Timeout=TimeSpan.FromMinutes(10)};client.DefaultRequestHeaders.UserAgent.ParseAdd("LCDPanelStudio/0.4.0");return client;}
    public static Version CurrentVersion=>typeof(ReleaseService).Assembly.GetName().Version??new Version(0,0,0);
    public static Version? ParseStableVersion(string tag)=>Regex.IsMatch(tag,@"^v?\d+\.\d+\.\d+$")&&Version.TryParse(tag.TrimStart('v'),out var version)?new Version(version.Major,version.Minor,version.Build,0):null;
    public static AppRelease ParseRelease(string json)
    {
        using var doc=JsonDocument.Parse(json);var root=doc.RootElement;
        if(root.GetProperty("draft").GetBoolean()||root.GetProperty("prerelease").GetBoolean())throw new InvalidDataException("This is not a stable application release.");
        string tag=root.GetProperty("tag_name").GetString()??"";
        var version=ParseStableVersion(tag)??throw new InvalidDataException("The published version is not recognized.");
        string name=$"LCDPanelStudio-Setup-{version.Major}.{version.Minor}.{version.Build}.exe";
        return new(version,tag,ParseAsset(root,name,200_000_000));
    }
    static ReleaseAsset ParseAsset(JsonElement root,string name,long maxSize)
    {
        var matches=root.GetProperty("assets").EnumerateArray().Where(a=>a.GetProperty("name").GetString()==name).ToArray();
        if(matches.Length!=1)throw new InvalidDataException("The release download is missing or ambiguous. Try again later.");
        var asset=matches[0];string url=asset.GetProperty("browser_download_url").GetString()??"";
        string digest=asset.TryGetProperty("digest",out var d)?d.GetString()??"":"";
        long size=asset.GetProperty("size").GetInt64();
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Host!="github.com"||!uri.AbsolutePath.StartsWith("/digitalrcs/LCDPanelStudio/releases/download/",StringComparison.Ordinal)||!uri.AbsolutePath.EndsWith("/"+name,StringComparison.Ordinal)||size<1||size>maxSize||!Regex.IsMatch(digest,@"^sha256:[0-9a-fA-F]{64}$"))throw new InvalidDataException("The release download could not be verified.");
        return new(name,url,size,digest[7..]);
    }
    static async Task<string> Metadata(string path,CancellationToken ct)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using var response=await Http.GetAsync(Api+path,HttpCompletionOption.ResponseHeadersRead,timeout.Token);response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(2_000_000,timeout.Token);
        return await response.Content.ReadAsStringAsync(timeout.Token);
    }
    public static async Task<AppRelease> LatestAsync(CancellationToken ct)=>ParseRelease(await Metadata("latest",ct));
    public static async Task<ReleaseAsset> ArtworkAsync(CancellationToken ct)
    {
        using var doc=JsonDocument.Parse(await Metadata("tags/artwork-v1",ct));
        return ParseAsset(doc.RootElement,"LCDPanelStudio-Artwork-v1.zip",100_000_000);
    }
    public static async Task<string> DownloadAsync(ReleaseAsset asset,IProgress<double>? progress,CancellationToken ct)
    {
        string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LCDPanelStudio","Downloads",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,asset.Name),partial=file+".partial";
        try {
            using var response=await Http.GetAsync(asset.Url,HttpCompletionOption.ResponseHeadersRead,ct);response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength is long length&&length!=asset.Size)throw new InvalidDataException("Download size differs from the release metadata.");
            await using(var input=await response.Content.ReadAsStreamAsync(ct))
            await using(var output=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true)) {
                byte[] buffer=new byte[81920];long total=0;int read;
                while((read=await input.ReadAsync(buffer,ct))>0) {total+=read;if(total>asset.Size)throw new InvalidDataException("Download exceeds the expected size.");await output.WriteAsync(buffer.AsMemory(0,read),ct);progress?.Report((double)total/asset.Size);}
                if(total!=asset.Size)throw new InvalidDataException("The download was incomplete.");
            }
            await using(var stream=File.OpenRead(partial)) {
                var hash=Convert.ToHexString(await SHA256.HashDataAsync(stream,ct));
                if(!hash.Equals(asset.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Download checksum did not match. Nothing was installed.");
            }
            ct.ThrowIfCancellationRequested();File.Move(partial,file);return file;
        } catch {if(File.Exists(partial))File.Delete(partial);throw;}
    }
}
