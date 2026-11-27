using System.Buffers.Binary;

namespace Panel.Core;

public static class Protocol
{
    public static ushort U16(ReadOnlySpan<byte> b, int p) => BinaryPrimitives.ReadUInt16LittleEndian(b[p..]);
    public static void Put16(Span<byte> b, int p, int n) => BinaryPrimitives.WriteUInt16LittleEndian(b[p..], checked((ushort)n));
    public static byte[] Frame(ushort sequence, byte commandClass, ReadOnlySpan<byte> payload)
    {
        if (payload.Length > 8000) throw new ArgumentOutOfRangeException(nameof(payload));
        var data = new byte[payload.Length + 12];
        data[0]=0xaa; data[1]=0x55; data[2]=data[3]=0xff;
        Put16(data,4,data.Length-6); Put16(data,6,sequence);
        data[8]=0xc1; data[9]=commandClass; payload.CopyTo(data.AsSpan(10));
        Put16(data,data.Length-2,Checksum(data.AsSpan(0,data.Length-2)));
        return data;
    }
    public static ushort Checksum(ReadOnlySpan<byte> bytes) { int sum=0; foreach(var b in bytes) sum+=b; return (ushort)(sum & 65535); }
    public static byte[] Tlv(byte tag, params byte[] data)
    {
        if (data.Length>65535) throw new ArgumentOutOfRangeException(nameof(data));
        byte[] length = data.Length<128 ? [(byte)data.Length] : data.Length<256 ? [129,(byte)data.Length] : [130,(byte)data.Length,(byte)(data.Length>>8)];
        return [tag,..length,..data];
    }
    public static IReadOnlyList<(byte Tag, byte[] Value)> ReadTlvs(ReadOnlySpan<byte> data)
    {
        var result=new List<(byte,byte[])>(); int p=0;
        while(p<data.Length) {
            if(p+2>data.Length) throw new InvalidDataException("Truncated response field");
            byte tag=data[p++], marker=data[p++]; int n=marker;
            if(marker==129) { if(p>=data.Length) throw new InvalidDataException("Truncated length"); n=data[p++]; }
            else if(marker==130) { if(p+2>data.Length) throw new InvalidDataException("Truncated length"); n=U16(data,p);p+=2; }
            else if(marker>130) throw new InvalidDataException("Unsupported length encoding");
            if(p+n>data.Length) throw new InvalidDataException("Truncated field payload");
            result.Add((tag,data.Slice(p,n).ToArray()));p+=n;
        }
        return result;
    }
}

public sealed class FrameDecoder
{
    private readonly List<byte> buffer=[];
    public int BufferedBytes=>buffer.Count;
    public IReadOnlyList<byte[]> Feed(ReadOnlySpan<byte> chunk)
    {
        var result=new List<byte[]>();
        // Process incrementally so even an unusually large notification cannot grow the buffer without bound.
        foreach(var b in chunk) {
            buffer.Add(b);
            while(buffer.Count>=2) {
                if(buffer[0]!=0xaa || buffer[1]!=0x55) { buffer.RemoveAt(0);continue; }
                if(buffer.Count<6) break;
                int length=buffer[4]+(buffer[5]<<8)+6;
                if(length<10 || length>8192) { buffer.RemoveAt(0);continue; }
                if(buffer.Count<length) break;
                var frame=buffer.GetRange(0,length).ToArray();
                if((frame[8]&128)!=0 && (length<12 || Protocol.Checksum(frame.AsSpan(0,length-2))!=Protocol.U16(frame,length-2))) {
                    buffer.RemoveAt(0);continue;
                }
                buffer.RemoveRange(0,length);result.Add(frame);
            }
        }
        return result;
    }
    public void Clear()=>buffer.Clear();
}
