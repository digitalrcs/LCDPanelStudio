using System.Collections.Concurrent;
using System.Text;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;

namespace Panel.Core;

public sealed record PanelDevice(ulong Address,string Name,short Signal)
{
    public string AddressText=>string.Join(":",Convert.ToHexString(BitConverter.GetBytes(Address).Reverse().Skip(2).ToArray()).Chunk(2).Select(x=>new string(x)));
    public override string ToString()=>$"{Name}  ·  {Signal} dBm";
}
public sealed record PanelInfo(string Identity,int Width,int Height,int Brightness,bool Power);

public sealed class PanelClient : IDisposable
{
    public static readonly Guid ServiceId=Guid.Parse("0000fff0-0000-1000-8000-00805f9b34fb");
    private BluetoothLEDevice? device;
    private GattDeviceService? service;
    private GattCharacteristic? write,notify;
    private readonly SemaphoreSlim transaction=new(1,1);
    private readonly object receiveLock=new();
    private readonly FrameDecoder decoder=new();
    private TaskCompletionSource<byte[]>? pending;
    private ushort expectedSequence,sequence=1;
    private byte expectedClass;
    public event Action<string>? Log;
    public event Action? Disconnected;
    public bool IsConnected=>device?.ConnectionStatus==BluetoothConnectionStatus.Connected && write!=null;
    public string Name=>device?.Name??"Not connected";
    public PanelInfo? Info {get;private set;}

    public static async Task<IReadOnlyList<PanelDevice>> ScanAsync(CancellationToken ct=default)
    {
        var found=new ConcurrentDictionary<ulong,PanelDevice>();
        var watcher=new BluetoothLEAdvertisementWatcher {ScanningMode=BluetoothLEScanningMode.Active};
        string? error=null;
        watcher.Received+=(_,e)=> {
            var name=e.Advertisement.LocalName;
            if(name.StartsWith("YS",StringComparison.OrdinalIgnoreCase)||name.StartsWith("TL",StringComparison.OrdinalIgnoreCase)||e.Advertisement.ServiceUuids.Contains(ServiceId))
                found.AddOrUpdate(e.BluetoothAddress,new PanelDevice(e.BluetoothAddress,string.IsNullOrEmpty(name)?"Compatible panel":name,e.RawSignalStrengthInDBm),(_,old)=>new PanelDevice(e.BluetoothAddress,string.IsNullOrEmpty(name)?old.Name:name,e.RawSignalStrengthInDBm));
        };
        watcher.Stopped+=(_,e)=> {if(e.Error!=BluetoothError.Success) error=e.Error.ToString();};
        watcher.Start();
        try { await Task.Delay(8000,ct); } finally { watcher.Stop(); }
        if(error!=null) throw new IOException($"Bluetooth scan failed: {error}. Enable Bluetooth in Windows Settings.");
        return found.Values.OrderByDescending(x=>x.Signal).ToArray();
    }
    public async Task ConnectAsync(ulong address,CancellationToken ct=default)
    {
        Dispose();
        try {
            device=await BluetoothLEDevice.FromBluetoothAddressAsync(address).AsTask(ct).WaitAsync(TimeSpan.FromSeconds(15),ct)
                ??throw new IOException("Windows could not open this panel. Close any phone app connected to it and try again.");
            var services=await device.GetGattServicesAsync(BluetoothCacheMode.Uncached).AsTask(ct).WaitAsync(TimeSpan.FromSeconds(15),ct);
            service=services.Services.FirstOrDefault(s=>s.Uuid==ServiceId);
            foreach(var other in services.Services.Where(s=>s!=service))other.Dispose();
            if(services.Status!=GattCommunicationStatus.Success||service==null) throw new IOException($"The panel did not expose its display service ({services.Status}). Close other Bluetooth apps and reconnect.");
            var chars=await service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached).AsTask(ct).WaitAsync(TimeSpan.FromSeconds(15),ct);
            if(chars.Status!=GattCommunicationStatus.Success) throw new IOException("Could not read Bluetooth characteristics.");
            write=chars.Characteristics.SingleOrDefault(c=>c.Uuid==Guid.Parse("0000fff2-0000-1000-8000-00805f9b34fb"));
            notify=chars.Characteristics.SingleOrDefault(c=>c.Uuid==Guid.Parse("0000fff1-0000-1000-8000-00805f9b34fb"));
            if(write==null||notify==null||!write.CharacteristicProperties.HasFlag(GattCharacteristicProperties.WriteWithoutResponse)||!notify.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Notify)) throw new IOException("Unsupported panel Bluetooth interface.");
            notify.ValueChanged+=Receive;
            var status=await notify.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify).AsTask(ct);
            if(status!=GattCommunicationStatus.Success) throw new IOException($"Could not enable panel responses: {status}");
            device.ConnectionStatusChanged+=ConnectionChanged;
            Log?.Invoke($"Connected to {Name}");
            await RefreshAsync(ct);
        } catch { Dispose();throw; }
    }
    private void ConnectionChanged(BluetoothLEDevice sender,object args)
    {
        if(sender.ConnectionStatus!=BluetoothConnectionStatus.Disconnected)return;
        lock(receiveLock) pending?.TrySetException(new IOException("Panel disconnected. Move closer, check power, and reconnect."));
        Log?.Invoke("Panel disconnected"); Disconnected?.Invoke();
    }
    private void Receive(GattCharacteristic sender,GattValueChangedEventArgs args)
    {
        using var reader=DataReader.FromBuffer(args.CharacteristicValue);
        var bytes=new byte[reader.UnconsumedBufferLength];reader.ReadBytes(bytes);
        lock(receiveLock) foreach(var frame in decoder.Feed(bytes)) {
            Log?.Invoke("RX "+Convert.ToHexString(frame));
            if(Protocol.U16(frame,6)==expectedSequence && frame[9]==expectedClass) pending?.TrySetResult(frame);
        }
    }
    public async Task<byte[]> SendAsync(byte[] payload,byte commandClass=2,CancellationToken ct=default)
    {
        await transaction.WaitAsync(ct);
        try {
            if(!IsConnected||write==null) throw new IOException("Connect to a panel first.");
            var seq=sequence++; if(sequence==0)sequence=1;
            var frame=Protocol.Frame(seq,commandClass,payload);
            var completion=new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock(receiveLock) {expectedSequence=seq;expectedClass=(byte)(commandClass|128);pending=completion;decoder.Clear();}
            Log?.Invoke($"TX #{seq}, class {commandClass}, {frame.Length} bytes");
            // Fit the negotiated ATT payload and retain the old app's conservative 180-byte ceiling.
            int chunk=Math.Clamp(service!.Session.MaxPduSize-3,20,180);
            for(int p=0;p<frame.Length;p+=chunk) {
                ct.ThrowIfCancellationRequested();
                using var writer=new DataWriter();writer.WriteBytes(frame.AsSpan(p,Math.Min(chunk,frame.Length-p)).ToArray());
                var status=await write.WriteValueAsync(writer.DetachBuffer(),GattWriteOption.WriteWithoutResponse).AsTask(ct).WaitAsync(TimeSpan.FromSeconds(8),ct);
                if(status!=GattCommunicationStatus.Success)throw new IOException($"Bluetooth write failed: {status}");
                await Task.Delay(12,ct);
            }
            var reply=await completion.Task.WaitAsync(TimeSpan.FromSeconds(6),ct);
            if(commandClass!=3 && (reply.Length<13||reply[10]!=0)) throw new IOException($"Panel rejected command (error {(reply.Length>10?reply[10]:255)}).");
            return reply;
        }
        finally {lock(receiveLock)pending=null;transaction.Release();}
    }
    public async Task<byte[]> QueryAsync(byte tag,CancellationToken ct=default)
    {
        var response=await SendAsync([tag,0],3,ct);
        int trailer=(response[8]&128)!=0?2:0;
        var fields=Protocol.ReadTlvs(response.AsSpan(10,response.Length-10-trailer));
        return fields.FirstOrDefault(x=>x.Tag==tag).Value??throw new IOException($"Panel did not return field {tag}.");
    }
    public async Task<IReadOnlyList<ProgramSlot>> ReadSlotsAsync(IEnumerable<byte> slots,CancellationToken ct=default) {
        var ids=ProgramSlots.ValidateIds(slots);var result=new List<ProgramSlot>();
        foreach(var batch in ids.Chunk(10)) {
            var reply=await SendAsync(Protocol.Tlv(53,batch),3,ct);
            int trailer=(reply[8]&128)!=0?2:0;
            var fields=Protocol.ReadTlvs(reply.AsSpan(10,reply.Length-10-trailer)).Where(f=>f.Tag==53).ToArray();
            if(fields.Length!=1)throw new IOException("Panel did not return stored-program details.");
            result.AddRange(ProgramSlots.Parse(fields[0].Value,batch));
        }
        return result;
    }
    public async Task RefreshAsync(CancellationToken ct=default)
    {
        string id=Encoding.ASCII.GetString(await QueryAsync(10,ct));
        var size=await QueryAsync(27,ct);if(size.Length<5)throw new IOException("Invalid panel dimensions");
        int w=Protocol.U16(size,1),h=Protocol.U16(size,3);
        if(w<1||h<1||w>512||h>512)throw new IOException($"Unsupported panel dimensions: {w} × {h}");
        var power=await QueryAsync(4,ct);var light=await QueryAsync(6,ct);
        Info=new(id,w,h,light.Length>1?light[1]:15,power.Length>1&&power[1]!=0);
        Log?.Invoke($"Panel: {w} × {h}; {id}");
    }
    public async Task UploadAsync(IReadOnlyList<byte[]> payloads,IProgress<double>? progress=null,CancellationToken ct=default)
    {
        for(int i=0;i<payloads.Count;i++) {await SendAsync(payloads[i],2,ct);progress?.Report((i+1d)/payloads.Count);}
    }
    public void Dispose()
    {
        if(notify!=null)notify.ValueChanged-=Receive;
        if(device!=null)device.ConnectionStatusChanged-=ConnectionChanged;
        lock(receiveLock){pending?.TrySetException(new IOException("Connection closed"));pending=null;decoder.Clear();}
        write=null;notify=null;service?.Dispose();service=null;device?.Dispose();device=null;Info=null;
    }
}
