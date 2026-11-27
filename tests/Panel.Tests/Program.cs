using Panel.Core;
using System.IO;
using Panel.Desktop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal static class Program
{
    static int passed;
    static void Check(string name,Action test) {test();passed++;Console.WriteLine("PASS "+name);}
    static void Assert(bool value,string error="Assertion failed") {if(!value)throw new Exception(error);}
    static void Throws(Action action) {try {action();}catch(ArgumentException){return;}catch(InvalidDataException){return;}catch(FormatException){return;}throw new Exception("Expected validation failure");}
    [STAThread] static void Main(string[] args)
    {
        if(args.FirstOrDefault()=="--pack"&&args.Length==2) {
            string root=Path.Combine(Path.GetTempPath(),"PanelActualPackTest-"+Guid.NewGuid().ToString("N"));
            try {Console.WriteLine($"Verified artwork archive: {ArtworkPack.Install(args[1],root)} assets");}
            finally {if(Directory.Exists(root))Directory.Delete(root,true);}return;
        }
        Check("stored slots distinguish empty, occupied and unknown",()=>{
            byte[] records=[0,..new byte[20],60,..Enumerable.Repeat((byte)1,20),89,..Enumerable.Repeat((byte)255,20)];
            var states=ProgramSlots.Parse(records,[0,60,89,5]);
            Assert(states[0].State==SlotState.Empty&&states[1].State==SlotState.Occupied&&states[2].State==SlotState.Unknown&&states[3].State==SlotState.Unknown);
            Assert(ProgramSlots.Parse([], [0]).Single().State==SlotState.Unknown);
            Throws(()=>ProgramSlots.Parse([0,1],[0]));
            Throws(()=>ProgramSlots.Parse([0,..new byte[20],0,..new byte[20]],[0]));
            Throws(()=>ProgramSlots.Parse([1,..new byte[20]],[0]));
        });
        Check("slot deletion targets only requested numbered programs",()=>{
            Assert(ProgramSlots.Delete([0]).SequenceEqual(new byte[]{8,2,0,0}));
            Assert(ProgramSlots.Delete([89]).SequenceEqual(new byte[]{8,2,0,89}));
            var all=ProgramSlots.Delete(Enumerable.Range(0,90).Select(i=>(byte)i));
            Assert(all.SequenceEqual(new byte[]{8,91,0}.Concat(Enumerable.Range(0,90).Select(i=>(byte)i))));
            Throws(()=>ProgramSlots.Delete([]));Throws(()=>ProgramSlots.Delete([90]));Throws(()=>ProgramSlots.Delete([255]));Throws(()=>ProgramSlots.Delete([0,0]));
        });
        DownloadChecks.Run(Check,(ok,message)=>Assert(ok,message));
        if(args.FirstOrDefault()=="--asset"&&args.Length==2) {
            var art=RenderService.Media(args[1],96,20,0,false);var original=File.ReadAllBytes(args[1]);
            Assert(art.UsesOriginalGif&&art.Resource().SequenceEqual(original));
            Console.WriteLine($"Original GIF upload: {original.Length:N0} bytes; previous re-encoded upload: {RenderService.Gif(art).Length:N0} bytes; {art.Frames.Count} frames. Byte preservation verified.");return;
        }
        if(args.FirstOrDefault()=="--library") {
            var assets=ArtworkLibrary.Load(ArtworkLibrary.Folder);Assert(assets.Count>0);
            int decoded=0;var failures=new List<string>();
            foreach(var asset in assets)try {var art=RenderService.Media(asset.FullPath,96,20,0,true);Assert(art.Frames.Count==asset.Frames,$"Frame count mismatch: {asset.Id}");decoded++;}catch(Exception ex){failures.Add($"{asset.Id}: {ex.Message}");}
            Console.WriteLine($"Library decode: {decoded}/{assets.Count}; animated: {assets.Count(a=>a.Frames>1)}; still: {assets.Count(a=>a.Frames<=1)}");
            foreach(var failure in failures)Console.WriteLine(failure);
            Assert(failures.Count==0,"Library assets failed decoding");return;
        }
        Check("library search and type filters",()=>{
            LibraryAsset[] assets=[new(){Id=1,Title="Blue Eyes",Frames=20},new(){Id=2,Title="Blue star",Frames=1},new(){Id=3,Title="Heart",Frames=2}];
            Assert(ArtworkLibrary.Filter(assets," blue ",0).Count==2);
            Assert(ArtworkLibrary.Filter(assets,"BLUE",1).Single().Id==1);
            Assert(ArtworkLibrary.Filter(assets,"",2).Single().Id==2);
            Assert(ArtworkLibrary.Filter(assets,"missing",0).Count==0);
        });
        Check("library skips missing and unsafe paths",()=>{
            var folder=Path.Combine(Path.GetTempPath(),"PanelLibraryTest-"+Guid.NewGuid());Directory.CreateDirectory(folder);
            try {
                File.WriteAllBytes(Path.Combine(folder,"one.gif"),[1]);
                File.WriteAllText(Path.Combine(folder,"manifest.json"),"[{\"Id\":1,\"File\":\"one.gif\",\"Thumbnail\":\"one.png\"},{\"File\":\"missing.gif\",\"Thumbnail\":\"one.png\"},{\"File\":\"../one.gif\",\"Thumbnail\":\"one.png\"},null]");
                Assert(ArtworkLibrary.Load(folder).Single().Id==1);
                File.WriteAllText(Path.Combine(folder,"manifest.json"),"not json");
                try {ArtworkLibrary.Load(folder);throw new Exception("Expected malformed manifest rejection");}catch(System.Text.Json.JsonException){}
            } finally {File.Delete(Path.Combine(folder,"one.gif"));File.Delete(Path.Combine(folder,"manifest.json"));Directory.Delete(folder);}
        });
        var golden=Convert.FromHexString("AA55FFFF08000100C1030A00D403");
        Check("panel-sized GIF stays byte-identical; resized GIF is rendered",()=>{
            var gif=RenderService.Gif(new Artwork([new byte[96*20*3],Enumerable.Repeat((byte)255,96*20*3).ToArray()],[80,170],96,20));
            string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".gif");
            try {
                File.WriteAllBytes(path,gif);
                foreach(int fit in new[]{0,1,2}) {
                    var exact=RenderService.Media(path,96,20,fit,false);Assert(exact.UsesOriginalGif);Assert(exact.Resource().SequenceEqual(gif));Assert(exact.Delays.SequenceEqual(new[]{80,170}));
                }
                var resized=RenderService.Media(path,48,10,0,true);Assert(!resized.UsesOriginalGif);
                using var stream=new MemoryStream(resized.Resource());var decoded=new GifBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                Assert(decoded.Frames.Count==2&&decoded.Frames.All(f=>f.PixelWidth==48&&f.PixelHeight==10));
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(RenderService.Bitmap(new byte[96*20*3],96,20)));
                using(var output=File.Create(path))png.Save(output);
                var still=RenderService.Media(path,96,20,0,true);Assert(!still.UsesOriginalGif&&System.Text.Encoding.ASCII.GetString(still.Resource(),0,6)=="YSTP01");
            } finally {File.Delete(path);}
        });
        Check("temporary uploads above former 60 KB cap preserve all bytes",()=>{
            var resource=Enumerable.Range(0,120123).Select(i=>(byte)i).ToArray();
            var packets=ContentEncoder.Program(resource,96,20,0,true);
            var joined=packets.Skip(2).SkipLast(1).SelectMany(p=>Protocol.ReadTlvs(p).Single(t=>t.Tag==19).Value).ToArray();
            Assert(joined.SequenceEqual(resource));Throws(()=>ContentEncoder.Program(new byte[8_000_001],96,20,0,true));
        });
        Check("device-info wire vector",()=>Assert(Protocol.Frame(1,3,[10,0]).SequenceEqual(golden)));
        Check("split at every boundary",()=>{for(int split=0;split<=golden.Length;split++){var d=new FrameDecoder();var a=d.Feed(golden.AsSpan(0,split)).Concat(d.Feed(golden.AsSpan(split))).ToArray();Assert(a.Length==1&&a[0].SequenceEqual(golden)&&d.BufferedBytes==0);}});
        Check("junk, concatenation, one byte notifications",()=>{var d=new FrameDecoder();var found=new List<byte[]>();foreach(var b in new byte[]{0,0xaa,0,0x55,1}.Concat(golden).Concat(golden))found.AddRange(d.Feed([b]));Assert(found.Count==2);});
        Check("bad checksum recovery",()=>{var bad=(byte[])golden.Clone();bad[^1]^=1;var d=new FrameDecoder();var frames=d.Feed([..bad,..golden]);Assert(frames.Count==1&&frames[0].SequenceEqual(golden));});
        Check("invalid length recovery",()=>{foreach(int length in new[]{3,65535}){byte[] bad=[0xaa,0x55,0,0,(byte)length,(byte)(length>>8)];var d=new FrameDecoder();Assert(d.Feed([..bad,..golden]).Count==1);}});
        Check("unchecksummed minimum and checksum minimum",()=>{byte[] small=[0xaa,0x55,0xff,0xff,4,0,1,0,1,0x82];Assert(new FrameDecoder().Feed(small).Count==1);small[8]=0x81;Assert(new FrameDecoder().Feed(small).Count==0);});
        Check("maximum frame and buffer bounds",()=>{var frame=new byte[8192];frame[0]=0xaa;frame[1]=0x55;Protocol.Put16(frame,4,8186);frame[8]=0x81;Protocol.Put16(frame,8190,Protocol.Checksum(frame.AsSpan(0,8190)));var d=new FrameDecoder();Assert(d.Feed(frame).Count==1);d.Feed(new byte[100000]);Assert(d.BufferedBytes<6);});
        Check("TLV boundary lengths and truncated data",()=>{foreach(int size in new[]{0,127,128,255,256,960}){var payload=Enumerable.Range(0,size).Select(x=>(byte)x).ToArray();var parsed=Protocol.ReadTlvs(Protocol.Tlv(19,payload));Assert(parsed.Count==1&&parsed[0].Value.SequenceEqual(payload));}Throws(()=>Protocol.ReadTlvs([10,129]));Throws(()=>Protocol.ReadTlvs([10,130,0]));Throws(()=>Protocol.ReadTlvs([10,2,1]));});
        Check("palette is RGB and rows pack independently",()=>{var data=ContentEncoder.Raster(3,2,[new byte[]{255,0,0, 0,0,255, 255,0,0, 0,0,255, 255,0,0, 0,0,255}]);Assert(data[14]==1);Assert(data.AsSpan(15,6).SequenceEqual(new byte[]{255,0,0,0,0,255}));Assert(data[21]==2&&data[22]==5);});
        Check("24-bit raster fallback",()=>{var colors=new byte[257*3];for(int i=0;i<257;i++){colors[i*3]=(byte)i;colors[i*3+1]=(byte)(i>>8);}var data=ContentEncoder.Raster(257,1,[colors]);Assert(data[14]==24&&data.AsSpan(15).SequenceEqual(colors));});
        Check("upload segmentation reassembles original resource",()=>{var resource=Enumerable.Range(0,2000).Select(x=>(byte)x).ToArray();var packets=ContentEncoder.Program(resource,96,20,0,true);Assert(packets.Count==6);var joined=new List<byte>();int index=0;foreach(var packet in packets.Skip(2).SkipLast(1)){var fields=Protocol.ReadTlvs(packet);var info=fields.Single(x=>x.Tag==18).Value;Assert(Protocol.U16(info,0)==3&&Protocol.U16(info,2)==index++);joined.AddRange(fields.Single(x=>x.Tag==19).Value);}Assert(joined.SequenceEqual(resource));Assert(Protocol.ReadTlvs(packets[0]).Single(x=>x.Tag==12).Value[0]==126);});
        Check("text rendering and GIF round-trip",()=>{var art=RenderService.Text("Hi","Consolas",16,true,Colors.Cyan,Colors.Black,true,5,96,20);Assert(art.Frames.Count>1&&art.Frames.Any(f=>f.Any(b=>b!=0)));var gif=art.Resource();using var stream=new MemoryStream(gif);var decoded=new GifBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);Assert(decoded.Frames.Count==art.Frames.Count,$"GIF frame count {decoded.Frames.Count}, expected {art.Frames.Count}");Assert(Convert.ToInt32(((BitmapMetadata)decoded.Frames[0].Metadata).GetQuery("/grctlext/Delay"))==art.Delays[0]/10,"GIF frame delay not preserved");});
        Check("input limits",()=>{Throws(()=>ContentEncoder.Raster(2,2,[new byte[1]]));Throws(()=>ContentEncoder.Program([1],96,20,90,false));Throws(()=>RenderService.ParseColor("oops"));});
        Console.WriteLine($"{passed} checks passed.");
        if(args.Length>1) {
            Directory.CreateDirectory(args[1]);
            var hello=RenderService.Text("HELLO, WINDOWS!","Consolas",16,true,Colors.Cyan,Colors.Black,true,5,96,20);
            var encoded=hello.Resource();File.WriteAllBytes(Path.Combine(args[1],"Hello-Windows.gif"),encoded);Console.WriteLine($"Sample animation: {encoded.Length} bytes / {hello.Frames.Count} frames");
            var project=new MainWindow.ProjectData {Text="HELLO, WINDOWS!",Drawing=new byte[96*20*3]};File.WriteAllText(Path.Combine(args[1],"Welcome.lcdpanel"),System.Text.Json.JsonSerializer.Serialize(project));
        }
        if(args.Length>0) {
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            Exception? failure=null;
            async void VideoTest() {
                try {var video=await VideoImporter.ImportAsync(args[0],96,20,0,null,CancellationToken.None);Assert(video.Frames.Count==20,"Expected 20 frames from the 2-second sample");Assert(video.Frames[0].Length==5760);Console.WriteLine("PASS native Windows MP4 import (20 frames)");}
                catch(Exception ex){failure=ex;}
                finally {dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }
            VideoTest();Dispatcher.Run();if(failure!=null)throw failure;
        }
    }
}

