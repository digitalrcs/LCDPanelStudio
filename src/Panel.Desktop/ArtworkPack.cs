using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;

namespace Panel.Desktop;
public static class ArtworkPack
{
    public static string LibraryRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LCDPanelStudio","Library");
    public static int Install(string zipPath,string libraryRoot,CancellationToken ct=default)
    {
        string name="pack-"+Guid.NewGuid().ToString("N"),folder=Path.Combine(libraryRoot,"Packs",name);
        Directory.CreateDirectory(folder);
        // A pack is staged separately. Only the final atomic pointer write activates it;
        // existing artwork and user files are never overwritten or removed.
        using(var archive=ZipFile.OpenRead(zipPath)) {
            if(archive.Entries.Count<1||archive.Entries.Count>20002)throw new InvalidDataException("Invalid artwork archive entry count.");
            long total=0;var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var entry in archive.Entries) {
                ct.ThrowIfCancellationRequested();string leaf=entry.FullName;
                if(!SafeName(leaf)||!seen.Add(leaf)||entry.Length<0||entry.Length>30_000_000||(total+=entry.Length)>200_000_000)throw new InvalidDataException("Unsupported artwork archive contents.");
                entry.ExtractToFile(Path.Combine(folder,leaf));
            }
        }
        string manifest=Path.Combine(folder,"manifest.json");
        if(!File.Exists(manifest)||new FileInfo(manifest).Length>20_000_000)throw new InvalidDataException("Artwork manifest is missing or too large.");
        var assets=JsonSerializer.Deserialize<List<LibraryAsset>>(File.ReadAllText(manifest))??throw new InvalidDataException("Invalid artwork manifest.");
        if(assets.Count==0||assets.Count>10000)throw new InvalidDataException("Invalid artwork count.");
        foreach(var asset in assets) {
            ct.ThrowIfCancellationRequested();
            if(asset==null||!SafeImageName(asset.File)||!SafeImageName(asset.Thumbnail)||asset.Width<1||asset.Height<1||asset.Width>512||asset.Height>512||asset.Frames<1||asset.Frames>400)throw new InvalidDataException("Invalid artwork entry.");
            Verify(Path.Combine(folder,asset.File),asset.Sha256);Verify(Path.Combine(folder,asset.Thumbnail),asset.ThumbnailSha256);
        }
        if(ArtworkLibrary.Load(folder).Count!=assets.Count)throw new InvalidDataException("Artwork pack is incomplete.");
        ct.ThrowIfCancellationRequested();
        string pointer=Path.Combine(libraryRoot,"active-pack.txt"),temporary=pointer+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(temporary,name);File.Move(temporary,pointer,true);return assets.Count;
    }
    static bool Leaf(string? name)=>!string.IsNullOrWhiteSpace(name)&&name==Path.GetFileName(name)&&!name.Contains('/')&&!name.Contains('\\')&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0;
    static bool SafeImageName(string? name)=>Leaf(name)&&new[]{".gif",".png",".jpg",".jpeg",".bmp"}.Contains(Path.GetExtension(name!).ToLowerInvariant());
    static bool SafeName(string name)=>SafeImageName(name)||name is "manifest.json" or "ATTRIBUTION.txt";
    static void Verify(string path,string expected)
    {
        if(expected.Length!=64||!File.Exists(path))throw new InvalidDataException("Artwork verification data is missing.");
        using var file=File.OpenRead(path);
        if(!Convert.ToHexString(SHA256.HashData(file)).Equals(expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Artwork file checksum mismatch.");
    }
}
