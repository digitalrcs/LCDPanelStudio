using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;
using System.Collections.Concurrent;
using Panel.Core;

if(args.Length>1 && args[1]=="delete-all-slots") {
    using var client=new PanelClient();client.Log+=Console.WriteLine;
    await client.ConnectAsync(Convert.ToUInt64(args[0],16));
    var ids=Enumerable.Range(0,90).Select(i=>(byte)i).ToArray();
    await client.SendAsync(ProgramSlots.Delete(ids));
    var slots=await client.ReadSlotsAsync(ids);
    Console.WriteLine($"DELETE VERIFIED: {slots.Count(s=>s.State==SlotState.Empty)} empty, {slots.Count(s=>s.State==SlotState.Occupied)} occupied, {slots.Count(s=>s.State==SlotState.Unknown)} unknown");
    if(slots.Any(s=>s.State!=SlotState.Empty))throw new Exception("Not all slots verified empty");
    return;
}
if(args.Length>1 && args[1]=="slot-cycle-test") {
    using var client=new PanelClient();client.Log+=Console.WriteLine;
    await client.ConnectAsync(Convert.ToUInt64(args[0],16));
    var info=client.Info!;var rgb=new byte[info.Width*info.Height*3];
    for(int y=0;y<info.Height;y++)for(int x=0;x<info.Width;x++)rgb[(y*info.Width+x)*3+Math.Min(2,x*3/info.Width)]=90;
    await client.UploadAsync(ContentEncoder.Program(ContentEncoder.Raster(info.Width,info.Height,[rgb]),info.Width,info.Height,0,false));
    var saved=(await client.ReadSlotsAsync([0])).Single();
    Console.WriteLine("AFTER SAVE: "+saved);
    if(saved.State!=SlotState.Occupied)throw new Exception("Saved slot not occupied");
    await client.SendAsync(ProgramSlots.Delete([0]));
    var deleted=(await client.ReadSlotsAsync([0])).Single();
    Console.WriteLine("AFTER DELETE: "+deleted);
    if(deleted.State!=SlotState.Empty)throw new Exception("Deleted slot not empty");
    return;
}

if(args.Length>1 && args[1]=="slots") {
    using var client=new PanelClient();client.Log+=Console.WriteLine;
    await client.ConnectAsync(Convert.ToUInt64(args[0],16));
    for(int start=0;start<90;start+=10) {
        var ids=Enumerable.Range(start,10).Select(i=>(byte)i).ToArray();
        var reply=await client.SendAsync(Protocol.Tlv(53,ids),3);
        Console.WriteLine("SLOTS "+start+" "+Convert.ToHexString(reply));
    }
    return;
}

if(args.Length>2 && (args[1]=="asset"||args[1]=="store")) {
    using var client=new PanelClient();client.Log+=Console.WriteLine;
    await client.ConnectAsync(Convert.ToUInt64(args[0],16));
    var info=client.Info!;var data=await File.ReadAllBytesAsync(args[2]);
    await client.UploadAsync(ContentEncoder.Program(data,info.Width,info.Height,60,args[1]!="store",stay:0));
    Console.WriteLine("Asset transfer complete, "+data.Length+" bytes");
    Console.WriteLine("PLAYLIST "+Convert.ToHexString(await client.QueryAsync(54)));return;
}

if(args.Length>1 && args[1]=="clock") {
    using var client=new PanelClient();client.Log+=Console.WriteLine;
    await client.ConnectAsync(Convert.ToUInt64(args[0],16));
    Console.WriteLine("PLAYLIST "+Convert.ToHexString(await client.QueryAsync(54)));
    await client.SendAsync(ContentEncoder.SetClock(DateTime.Now));
    await client.SendAsync(Protocol.Tlv(51,0,0));
    Console.WriteLine("Clock command acknowledged.");return;
}

if(args.Length>1 && args[1]=="demo") {
    using var client=new PanelClient();client.Log+=Console.WriteLine;
    await client.ConnectAsync(Convert.ToUInt64(args[0],16));
    var info=client.Info!;
    var rgb=new byte[info.Width*info.Height*3];
    for(int y=0;y<info.Height;y++)for(int x=0;x<info.Width;x++) {
        int p=(y*info.Width+x)*3;
        if(y==0||y==info.Height-1||x==0||x==info.Width-1) { rgb[p]=rgb[p+1]=rgb[p+2]=60; }
        else {rgb[p+(x/(info.Width/3))%3]=100;}
    }
    await client.UploadAsync(ContentEncoder.Program(ContentEncoder.Raster(info.Width,info.Height,[rgb]),info.Width,info.Height,89,true));
    Console.WriteLine("Temporary color test acknowledged by panel.");return;
}

if (args.Length == 0) {
    var seen = new ConcurrentDictionary<ulong,string>();
    var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
    watcher.Received += (_, e) => {
        var name = e.Advertisement.LocalName;
        if (!string.IsNullOrEmpty(name) && seen.TryAdd(e.BluetoothAddress, name))
            Console.WriteLine($"{e.BluetoothAddress:X12} | {name} | RSSI {e.RawSignalStrengthInDBm} | {string.Join(',', e.Advertisement.ServiceUuids)}");
    };
    watcher.Stopped += (_,e) => Console.WriteLine($"Scan stopped: {e.Error}");
    watcher.Start();
    await Task.Delay(18000);
    watcher.Stop();
    return;
}
using var device = await BluetoothLEDevice.FromBluetoothAddressAsync(Convert.ToUInt64(args[0].Replace(":", ""),16));
if (device is null) throw new Exception("Device could not be opened");
Console.WriteLine($"Connected device: {device.Name}");
var result = await device.GetGattServicesAsync(BluetoothCacheMode.Uncached);
Console.WriteLine($"Service discovery: {result.Status}");
foreach (var service in result.Services) {
    Console.WriteLine($"Service {service.Uuid}");
    var chars = await service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
    foreach (var c in chars.Characteristics) Console.WriteLine($"  {c.Uuid} {c.CharacteristicProperties}");
    if (service.Uuid == Guid.Parse("0000fff0-0000-1000-8000-00805f9b34fb") && args.Contains("query")) {
        var notify = chars.Characteristics.Single(c => c.Uuid.ToString().StartsWith("0000fff1"));
        var write = chars.Characteristics.Single(c => c.Uuid.ToString().StartsWith("0000fff2"));
        notify.ValueChanged += (_,e) => {
            using var reader=DataReader.FromBuffer(e.CharacteristicValue); var bytes=new byte[reader.UnconsumedBufferLength]; reader.ReadBytes(bytes);
            Console.WriteLine("RX " + Convert.ToHexString(bytes) + " | " + System.Text.Encoding.ASCII.GetString(bytes));
        };
        Console.WriteLine("Notify: " + await notify.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify));
        ushort sequence=1;
        foreach (byte tag in new byte[]{10,27,4,6}) {
            var frame = new byte[]{0xaa,0x55,0xff,0xff,8,0,(byte)sequence++,0,0xc1,3,tag,0,0,0};
            var sum=frame.Sum(b=>(int)b); frame[^2]=(byte)sum; frame[^1]=(byte)(sum>>8);
            using var writer=new DataWriter();writer.WriteBytes(frame);
            Console.WriteLine("TX " + Convert.ToHexString(frame));
            Console.WriteLine(await write.WriteValueAsync(writer.DetachBuffer(),GattWriteOption.WriteWithoutResponse));
            await Task.Delay(1500);
        }
    }
    service.Dispose();
}
