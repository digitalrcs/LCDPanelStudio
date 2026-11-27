using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing=System.Drawing;
using Panel.Core;

namespace Panel.Desktop;

public sealed record Artwork(IReadOnlyList<byte[]> Frames,IReadOnlyList<int> Delays,int Width,int Height)
{
    internal byte[]? OriginalGif {get;init;}
    public bool UsesOriginalGif=>OriginalGif!=null;
    public byte[] Resource()=>OriginalGif is {} gif?(byte[])gif.Clone():Frames.Count==1?ContentEncoder.Raster(Width,Height,Frames):RenderService.Gif(this);
}
public static class RenderService
{
    public static Color ParseColor(string text) {
        if(text.Length!=7||text[0]!='#')throw new FormatException("Use colors in #RRGGBB format, such as #54F5CD.");
        return Color.FromRgb(Convert.ToByte(text.Substring(1,2),16),Convert.ToByte(text.Substring(3,2),16),Convert.ToByte(text.Substring(5,2),16));
    }
    public static BitmapSource Bitmap(byte[] rgb,int width,int height) {
        var image=BitmapSource.Create(width,height,96,96,PixelFormats.Rgb24,null,rgb,width*3);image.Freeze();return image;
    }
    public static byte[] Rgb(BitmapSource source) {
        var converted=new FormatConvertedBitmap(source,PixelFormats.Rgb24,null,0);var rgb=new byte[converted.PixelWidth*converted.PixelHeight*3];converted.CopyPixels(rgb,converted.PixelWidth*3,0);return rgb;
    }
    public static Artwork Text(string text,string font,int size,bool bold,Color color,Color background,bool scroll,int speed,int width,int height) {
        if(string.IsNullOrWhiteSpace(text))text=" ";
        if(text.Length>500)throw new ArgumentException("Keep messages to 500 characters or fewer.");
        var formatted=new FormattedText(text,CultureInfo.GetCultureInfo("en-US"),FlowDirection.LeftToRight,new Typeface(new FontFamily(font),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal),size,new SolidColorBrush(color),1);
        int textWidth=(int)Math.Ceiling(formatted.WidthIncludingTrailingWhitespace);
        if(textWidth>3000)throw new ArgumentException("This message is too wide. Shorten it or use a smaller font.");
        int step=Math.Max(1,(textWidth+width)/350);
        var frames=new List<byte[]>();var delays=new List<int>();
        int frameCount=scroll?Math.Min(400,(textWidth+width)/step+1):1;
        for(int i=0;i<frameCount;i++) {
            double x=scroll?width-i*step:(width-formatted.Width)/2;
            var visual=new DrawingVisual();TextOptions.SetTextRenderingMode(visual,TextRenderingMode.Aliased);
            using(var dc=visual.RenderOpen()) {dc.DrawRectangle(new SolidColorBrush(background),null,new Rect(0,0,width,height));dc.DrawText(formatted,new Point(x,(height-formatted.Height)/2));}
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
            var rgb=Rgb(bitmap);
            // A two-color pixel font is crisper on LEDs and dramatically smaller than anti-aliased GIFs.
            for(int p=0;p<rgb.Length;p+=3) {
                int foreground=Math.Abs(rgb[p]-color.R)+Math.Abs(rgb[p+1]-color.G)+Math.Abs(rgb[p+2]-color.B);
                int back=Math.Abs(rgb[p]-background.R)+Math.Abs(rgb[p+1]-background.G)+Math.Abs(rgb[p+2]-background.B);
                var selected=foreground<back?color:background;rgb[p]=selected.R;rgb[p+1]=selected.G;rgb[p+2]=selected.B;
            }
            frames.Add(rgb);delays.Add(Math.Clamp(140-speed*10,30,130));
        }
        return new(frames,delays,width,height);
    }
    public static Artwork Media(string path,int width,int height,int fit,bool nearest) {
        if(new FileInfo(path).Length>30_000_000)throw new ArgumentException("Choose a file smaller than 30 MB.");
        var sourceBytes=File.ReadAllBytes(path);
        using var sourceStream=new MemoryStream(sourceBytes,false);
        using var file=Drawing.Image.FromStream(sourceStream);
        if((long)file.Width*file.Height>40_000_000)throw new ArgumentException("Image exceeds 40 megapixels.");
        var frames=new List<byte[]>();var delays=new List<int>();
        bool animated=file.FrameDimensionsList.Contains(Drawing.Imaging.FrameDimension.Time.Guid);
        int count=animated?file.GetFrameCount(Drawing.Imaging.FrameDimension.Time):1;
        if(count>400)throw new ArgumentException("Use a GIF with 400 frames or fewer.");
        byte[]? delayData=null;
        if(animated&&file.PropertyIdList.Contains(0x5100))delayData=file.GetPropertyItem(0x5100)?.Value;
        for(int index=0;index<count;index++) {
            if(animated)file.SelectActiveFrame(Drawing.Imaging.FrameDimension.Time,index);
            using var scaled=new Drawing.Bitmap(width,height,Drawing.Imaging.PixelFormat.Format24bppRgb);
            using(var g=Drawing.Graphics.FromImage(scaled)) {
                g.Clear(Drawing.Color.Black);g.InterpolationMode=nearest?Drawing.Drawing2D.InterpolationMode.NearestNeighbor:Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=Drawing.Drawing2D.PixelOffsetMode.Half;
                double ratio=fit==1?Math.Max((double)width/file.Width,(double)height/file.Height):Math.Min((double)width/file.Width,(double)height/file.Height);
                int w=fit==2?width:Math.Max(1,(int)Math.Round(file.Width*ratio)),h=fit==2?height:Math.Max(1,(int)Math.Round(file.Height*ratio));
                g.DrawImage(file,new Drawing.Rectangle((width-w)/2,(height-h)/2,w,h));
            }
            var rgb=new byte[width*height*3];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++) {var c=scaled.GetPixel(x,y);int p=(y*width+x)*3;rgb[p]=c.R;rgb[p+1]=c.G;rgb[p+2]=c.B;}
            frames.Add(rgb);
            delays.Add(delayData!=null&&delayData.Length>=index*4+4?Math.Clamp(BitConverter.ToInt32(delayData,index*4)*10,20,60000):100);
        }
        // Keep panel-sized GIF compression, palettes, disposal and timing intact.
        // Preview decoding is independent of the bytes uploaded to the device.
        return new(frames,delays,width,height) {OriginalGif=count>1&&file.RawFormat.Guid==Drawing.Imaging.ImageFormat.Gif.Guid&&file.Width==width&&file.Height==height?sourceBytes:null};
    }
    public static byte[] Gif(Artwork art) {
        if(art.Frames.Count<1||art.Frames.Count!=art.Delays.Count||art.Width<1||art.Height<1||art.Frames.Any(f=>f.Length!=art.Width*art.Height*3))throw new ArgumentException("Invalid animation frames");
        var encoder=new GifBitmapEncoder();
        var palette=new Dictionary<int,int>();
        foreach(var frame in art.Frames) {
            for(int i=0;i<frame.Length;i+=3) {int color=(frame[i]<<16)|(frame[i+1]<<8)|frame[i+2];if(!palette.ContainsKey(color))palette.Add(color,palette.Count);if(palette.Count>256)break;}
            if(palette.Count>256)break;
        }
        bool quantize=palette.Count>256;
        if(quantize){palette.Clear();for(int r=0;r<8;r++)for(int g=0;g<8;g++)for(int b=0;b<4;b++)palette.Add(((r*255/7)<<16)|((g*255/7)<<8)|(b*255/3),palette.Count);}
        var colors=palette.Keys.Select(c=>Color.FromRgb((byte)(c>>16),(byte)(c>>8),(byte)c)).ToList();
        if(colors.Count==1)colors.Add(colors[0]);
        var bitmapPalette=new BitmapPalette(colors);
        int bits=colors.Count<=2?1:colors.Count<=4?2:colors.Count<=16?4:8;
        var pixelFormat=bits==1?PixelFormats.Indexed1:bits==2?PixelFormats.Indexed2:bits==4?PixelFormats.Indexed4:PixelFormats.Indexed8;
        int stride=(art.Width*bits+7)/8;
        for(int i=0;i<art.Frames.Count;i++) {
            var meta=new BitmapMetadata("gif");meta.SetQuery("/grctlext/Delay",(ushort)Math.Clamp(art.Delays[i]/10,2,6000));meta.SetQuery("/grctlext/Disposal",(byte)1);
            var pixels=new byte[stride*art.Height];var rgb=art.Frames[i];
            for(int y=0;y<art.Height;y++)for(int x=0;x<art.Width;x++) {
                int pixelOffset=(y*art.Width+x)*3;
                int color=(rgb[pixelOffset]<<16)|(rgb[pixelOffset+1]<<8)|rgb[pixelOffset+2];
                int paletteIndex=quantize?((rgb[pixelOffset]>>5)<<5)|((rgb[pixelOffset+1]>>5)<<2)|(rgb[pixelOffset+2]>>6):palette[color];
                pixels[y*stride+x*bits/8]|=(byte)(paletteIndex<<(8-bits-x*bits%8));
            }
            var image=BitmapSource.Create(art.Width,art.Height,96,96,pixelFormat,bitmapPalette,pixels,stride);
            encoder.Frames.Add(BitmapFrame.Create(image,null,meta,null));
        }
        using var stream=new MemoryStream();encoder.Save(stream);
        // Windows' GIF encoder does not reliably retain per-frame control metadata.
        // Walk the container blocks and supply explicit delays without touching LZW data.
        var raw=stream.ToArray();using var result=new MemoryStream();
        int p=13+((raw[10]&128)!=0?3*(1<<((raw[10]&7)+1)):0),index=0;
        result.Write(raw,0,p);
        result.Write(new byte[]{0x21,0xff,11,(byte)'N',(byte)'E',(byte)'T',(byte)'S',(byte)'C',(byte)'A',(byte)'P',(byte)'E',(byte)'2',(byte)'.',(byte)'0',3,1,0,0,0});
        int SkipBlocks(int at) {while(at<raw.Length){int n=raw[at++];if(n==0)return at;at=checked(at+n);}throw new InvalidDataException("Invalid GIF sub-blocks");}
        while(p<raw.Length) {
            if(raw[p]==0x3b){result.WriteByte(0x3b);break;}
            if(raw[p]==0x21) {int end=SkipBlocks(p+2);if(raw[p+1]!=0xf9&&raw[p+1]!=0xff)result.Write(raw,p,end-p);p=end;continue;}
            if(raw[p]!=0x2c||p+10>raw.Length||index>=art.Frames.Count)throw new InvalidDataException("Invalid GIF image block");
            int delay=Math.Clamp(art.Delays[index++]/10,2,6000);
            result.Write(new byte[]{0x21,0xf9,4,4,(byte)delay,(byte)(delay>>8),0,0});
            int imageEnd=p+10+((raw[p+9]&128)!=0?3*(1<<((raw[p+9]&7)+1)):0);
            imageEnd=SkipBlocks(imageEnd+1); // skip LZW minimum code size, then sub-blocks
            result.Write(raw,p,imageEnd-p);p=imageEnd;
        }
        if(index!=art.Frames.Count)throw new InvalidDataException("GIF frame count changed while encoding");
        return result.ToArray();
    }
}
