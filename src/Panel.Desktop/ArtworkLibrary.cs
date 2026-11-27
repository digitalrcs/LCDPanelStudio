using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Panel.Desktop;
public sealed class LibraryAsset
{
    public int Id {get;set;}
    public string Title {get;set;}="Untitled";
    public string OriginalTitle {get;set;}="";
    public string File {get;set;}="";
    public string Thumbnail {get;set;}="";
    public string Author {get;set;}="";
    public int Width {get;set;}
    public int Height {get;set;}
    public int Frames {get;set;}
    public string Sha256 {get;set;}="";
    public string ThumbnailSha256 {get;set;}="";
    public string FullPath {get;set;}="";
    public string ThumbnailPath {get;set;}="";
    public string Detail=>$"{Width} × {Height} · {(Frames>1?$"Animated · {Frames} frames":"Still image")}";
}
public static class ArtworkLibrary
{
    public static string Folder {
        get {
            var root=ArtworkPack.LibraryRoot;var pointer=Path.Combine(root,"active-pack.txt");
            if(System.IO.File.Exists(pointer)) {
                string name=System.IO.File.ReadAllText(pointer).Trim();
                if(System.Text.RegularExpressions.Regex.IsMatch(name,@"^pack-[0-9a-f]{32}$")) {
                    string pack=Path.Combine(root,"Packs",name);if(Directory.Exists(pack))return pack;
                }
            }
            return Path.Combine(root,"Artwork");
        }
    }
    public static IReadOnlyList<LibraryAsset> Load(string folder)
    {
        string manifest=Path.Combine(folder,"manifest.json");
        if(!System.IO.File.Exists(manifest))return [];
        if(new FileInfo(manifest).Length>20_000_000)throw new InvalidDataException("Library catalog is too large.");
        var entries=JsonSerializer.Deserialize<List<LibraryAsset?>>(System.IO.File.ReadAllText(manifest))??[];
        var result=new List<LibraryAsset>();
        foreach(var item in entries) {
            if(item==null||!IsLeaf(item.File)||!IsLeaf(item.Thumbnail))continue;
            item.FullPath=Path.Combine(folder,item.File);item.ThumbnailPath=Path.Combine(folder,item.Thumbnail);
            if(!System.IO.File.Exists(item.FullPath))continue;
            result.Add(item);
        }
        return result;
    }
    static bool IsLeaf(string? name)=>!string.IsNullOrWhiteSpace(name)&&name==Path.GetFileName(name)&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0&&name!="."&&name!="..";
    public static IReadOnlyList<LibraryAsset> Filter(IEnumerable<LibraryAsset> assets,string search,int kind)
        =>assets.Where(a=>(kind==0||(kind==1?a.Frames>1:a.Frames<=1))&&
            ($"{a.Title} {a.OriginalTitle} {a.Id}".Contains(search.Trim(),StringComparison.OrdinalIgnoreCase))).ToArray();
}
