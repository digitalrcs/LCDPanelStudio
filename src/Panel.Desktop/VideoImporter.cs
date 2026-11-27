using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Editing;
using Windows.Storage;

namespace Panel.Desktop;
public static class VideoImporter
{
    public static async Task<Artwork> ImportAsync(string path,int width,int height,int fit,IProgress<double>? progress,CancellationToken ct)
    {
        var file=await StorageFile.GetFileFromPathAsync(path).AsTask(ct);
        var clip=await MediaClip.CreateFromFileAsync(file).AsTask(ct).WaitAsync(TimeSpan.FromSeconds(20),ct);
        if(clip.OriginalDuration.TotalSeconds>15)throw new ArgumentException("Choose a video of 15 seconds or less. Trim longer clips before importing.");
        var composition=new MediaComposition();composition.Clips.Add(clip);
        var frames=new List<byte[]>();var delays=new List<int>();
        int count=Math.Max(1,(int)Math.Ceiling(clip.OriginalDuration.TotalSeconds*10));
        for(int i=0;i<count;i++) {
            ct.ThrowIfCancellationRequested();
            using var thumbnail=await composition.GetThumbnailAsync(TimeSpan.FromSeconds(i/10d),width*2,0,VideoFramePrecision.NearestFrame).AsTask(ct).WaitAsync(TimeSpan.FromSeconds(15),ct);
            using var stream=thumbnail.AsStreamForRead();
            var source=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            double scale=fit==1?Math.Max((double)width/source.PixelWidth,(double)height/source.PixelHeight):Math.Min((double)width/source.PixelWidth,(double)height/source.PixelHeight);
            double w=fit==2?width:source.PixelWidth*scale,h=fit==2?height:source.PixelHeight*scale;
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()){dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,width,height));dc.DrawImage(source,new Rect((width-w)/2,(height-h)/2,w,h));}
            var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(visual);frames.Add(RenderService.Rgb(bmp));delays.Add(100);progress?.Report((i+1d)/count);
        }
        return new(frames,delays,width,height);
    }
}
