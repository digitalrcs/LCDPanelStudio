using System.Text;

namespace Panel.Core;

public static class ContentEncoder
{
    public static byte[] Raster(int width,int height,IReadOnlyList<byte[]> rgbFrames,int validWidth=0)
    {
        if(width<1||height<1||width>4096||height>512||rgbFrames.Count<1||rgbFrames.Count>600)throw new ArgumentOutOfRangeException(nameof(width));
        if(rgbFrames.Any(f=>f.Length!=checked(width*height*3)))throw new ArgumentException("RGB frame dimensions do not match");
        if((long)width*height*rgbFrames.Count>8_000_000)throw new ArgumentException("Animation is too large; shorten it or reduce the frame rate.");
        var palette=new Dictionary<int,int>();
        foreach(var frame in rgbFrames) {
            for(int i=0;i<frame.Length;i+=3) {
                int color=(frame[i]<<16)|(frame[i+1]<<8)|frame[i+2];
                if(!palette.ContainsKey(color))palette.Add(color,palette.Count);
                if(palette.Count>256)break;
            }
            if(palette.Count>256)break;
        }
        int bits=palette.Count<=2?1:palette.Count<=4?2:palette.Count<=16?4:palette.Count<=256?8:24;
        int stride=(width*bits+7)/8,paletteBytes=bits==24?0:3*(1<<bits);
        var result=new byte[15+paletteBytes+stride*height*rgbFrames.Count];
        Encoding.ASCII.GetBytes("YSTP01").CopyTo(result,0);
        Protocol.Put16(result,6,width);Protocol.Put16(result,8,height);Protocol.Put16(result,10,rgbFrames.Count);
        Protocol.Put16(result,12,validWidth>0?validWidth:width);result[14]=(byte)bits;
        if(bits!=24)foreach(var (color,index) in palette) {
            int p=15+index*3;result[p]=(byte)(color>>16);result[p+1]=(byte)(color>>8);result[p+2]=(byte)color;
        }
        int offset=15+paletteBytes;
        foreach(var frame in rgbFrames) {
            for(int y=0;y<height;y++) {
                if(bits==24)frame.AsSpan(y*width*3,width*3).CopyTo(result.AsSpan(offset));
                else for(int x=0;x<width;x++) {
                    int p=(y*width+x)*3,color=(frame[p]<<16)|(frame[p+1]<<8)|frame[p+2];
                    result[offset+(x*bits/8)]|=(byte)(palette[color]<<(x*bits%8));
                }
                offset+=stride;
            }
        }
        return result;
    }
    // Independent implementation of the observed TLV protocol. Slot is zero-based.
    public static IReadOnlyList<byte[]> Program(byte[] resource,int panelWidth,int panelHeight,int slot,bool temporary,byte effect=1,byte speed=9,byte stay=3)
    {
        if(slot<0||slot>89)throw new ArgumentOutOfRangeException(nameof(slot));
        if(panelWidth<1||panelHeight<1||panelWidth>512||panelHeight>512)throw new ArgumentOutOfRangeException(nameof(panelWidth));
        if(resource.Length<1||resource.Length>8_000_000)throw new ArgumentException("Resource size is outside supported limits.");
        byte id=temporary?(byte)126:(byte)slot,storage=temporary?(byte)0:(byte)1;
        byte[] playback=temporary?Protocol.Tlv(28,0,2,3,0):Protocol.Tlv(28,0,0,1,0,3,0);
        byte[] region=new byte[9];Protocol.Put16(region,4,panelWidth);Protocol.Put16(region,6,panelHeight);region[8]=0;
        List<byte[]> packets= [
            [..Protocol.Tlv(8,0,id),..Protocol.Tlv(9,storage),..Protocol.Tlv(12,id),..playback,..Protocol.Tlv(13,0),..Protocol.Tlv(29,region)],
            [..Protocol.Tlv(9,storage),..Protocol.Tlv(12,id),..Protocol.Tlv(13,0),..Protocol.Tlv(14,0),..Protocol.Tlv(20,effect,speed,stay),..Protocol.Tlv(17,0,1,0,10)]
        ];
        const int chunk=960;int count=(resource.Length+chunk-1)/chunk;
        for(int index=0;index<count;index++) {
            byte[] part=new byte[7];Protocol.Put16(part,0,count);Protocol.Put16(part,2,index);Protocol.Put16(part,4,chunk);
            packets.Add([..Protocol.Tlv(9,storage),..Protocol.Tlv(12,id),..Protocol.Tlv(13,0),..Protocol.Tlv(14,0),..Protocol.Tlv(18,part),..Protocol.Tlv(19,resource.AsSpan(index*chunk,Math.Min(chunk,resource.Length-index*chunk)).ToArray())]);
        }
        packets.Add(Protocol.Tlv(24,2,id,0,0,255,255));
        return packets;
    }
    public static byte[] SetClock(DateTime time) {
        var b=new byte[9];Protocol.Put16(b,0,time.Year-2000);b[2]=(byte)time.Month;b[3]=(byte)time.Day;b[4]=(byte)time.Hour;b[5]=(byte)time.Minute;b[6]=(byte)time.Second;Protocol.Put16(b,7,time.Millisecond);
        return Protocol.Tlv(5,b);
    }
}
