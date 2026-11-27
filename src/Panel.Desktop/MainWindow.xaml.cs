using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Panel.Core;

namespace Panel.Desktop;
public partial class MainWindow : Window
{
    readonly PanelClient client=new();
    readonly DispatcherTimer previewTimer=new();
    readonly DispatcherTimer editTimer=new() {Interval=TimeSpan.FromMilliseconds(250)};
    readonly Stack<byte[]> undo=new();
    readonly StringBuilder log=new();
    CancellationTokenSource? operation;
    bool ready,drawing;
    int width=96,height=20,previewIndex;
    byte[] canvas=new byte[96*20*3];
    string? mediaPath;
    Artwork? artwork;
    public MainWindow() {
        InitializeComponent();
        FontChoice.ItemsSource=new[]{"Segoe UI","Arial","Consolas","Verdana","Tahoma","Impact","Courier New"};FontChoice.SelectedItem="Consolas";
        Slot.ItemsSource=slotStates;Slot.SelectedIndex=60;
        previewTimer.Tick+=(_,_)=>AdvancePreview();
        editTimer.Tick+=(_,_)=> {editTimer.Stop();UpdatePreview();};
        client.Log+=line=>Dispatcher.BeginInvoke(()=>AppendLog(line));
        client.Disconnected+=()=>Dispatcher.BeginInvoke(()=> {ForgetSlots();ConnectionLabel.Text="Disconnected";Status.Text="Panel disconnected. Check power and reconnect.";});
        ready=true;UpdatePreview();ReloadLibrary(null,null);Loaded+=StartOnlineServices;
        AppendLog("LCD Panel Studio 0.5.0 — Windows Bluetooth controller");
    }
    void AppendLog(string line) {
        log.AppendLine($"{DateTime.Now:HH:mm:ss}  {line}");
        if(log.Length>120000)log.Remove(0,log.Length-90000);
        Activity.Text=log.ToString();Activity.ScrollToEnd();
    }
    async Task Run(string action,Func<CancellationToken,Task> work) {
        if(operation!=null)return;
        operation=new();var ct=operation.Token;
        UpdatesButton.IsEnabled=false;ConnectionControls.IsEnabled=false;EditorTabs.IsEnabled=false;CancelButton.IsEnabled=true;Progress.Value=0;Status.Text=action;
        try {await work(ct);Status.Text=$"{action} — complete.";}
        catch(OperationCanceledException) {Status.Text="Cancelled. A partially transferred design may need to be sent again.";AppendLog(Status.Text);}
        catch(Exception ex) {Status.Text=ex is TimeoutException?"The panel did not respond in time. Reconnect and try again.":ex.Message;AppendLog("ERROR: "+ex.Message);}
        finally {operation.Dispose();operation=null;UpdatesButton.IsEnabled=true;ConnectionControls.IsEnabled=true;EditorTabs.IsEnabled=true;CancelButton.IsEnabled=false;}
    }
    async void Scan(object sender,RoutedEventArgs e)=>await Run("Scanning for nearby panels",async ct=> {
        DeviceList.ItemsSource=await PanelClient.ScanAsync(ct);DeviceList.SelectedIndex=0;
        if(DeviceList.Items.Count==0)throw new IOException("No compatible panels found. Check power and Windows Bluetooth; disconnect the phone app.");
    });
    async void Connect(object sender,RoutedEventArgs e)=>await Run("Connecting",async ct=> {
        if(DeviceList.SelectedItem is not PanelDevice selected)throw new IOException("Scan and select a panel first.");
        ConnectionLabel.Text="Connecting…";DeviceDetail.Text="Opening the Bluetooth display service.";
        await client.ConnectAsync(selected.Address,ct);
        var info=client.Info!;width=info.Width;height=info.Height;
        if(canvas.Length!=width*height*3) {canvas=new byte[width*height*3];undo.Clear();}
        ConnectionLabel.Text=client.Name;DeviceDetail.Text=$"{width} × {height} pixels\n{info.Identity.Split(',').ElementAtOrDefault(2)}\nBluetooth connected";
        SizeLabel.Text=$"{width} × {height} pixels · connected";Brightness.Value=info.Brightness;
        UpdatePreview();
        await ReadSlotsSafely(ct);
    });
    void Disconnect(object sender,RoutedEventArgs e) {client.Dispose();ForgetSlots();ConnectionLabel.Text="Not connected";DeviceDetail.Text="Scan and connect when you’re ready.";SizeLabel.Text=$"{width} × {height} pixels · offline";Status.Text="Disconnected. You can keep editing offline.";}
    void Cancel(object sender,RoutedEventArgs e)=>operation?.Cancel();
    int Number(string text,int min,int max,string label) {if(!int.TryParse(text,out int value)||value<min||value>max)throw new ArgumentException($"{label} must be between {min} and {max}.");return value;}
    byte SelectedSlot=>(byte)Math.Max(0,Slot.SelectedIndex);
    async Task Command(string label,byte[] payload)=>await Run(label,async ct=>{await client.SendAsync(payload,2,ct);});
    async void ApplyBrightness(object s,RoutedEventArgs e)=>await Command("Setting brightness",Protocol.Tlv(6,0,(byte)Brightness.Value));
    async void PowerOn(object s,RoutedEventArgs e)=>await Command("Turning screen on",Protocol.Tlv(4,0,1));
    async void PowerOff(object s,RoutedEventArgs e)=>await Command("Turning screen off",Protocol.Tlv(4,0,0));
    async void Rotate(object s,RoutedEventArgs e)=>await Command("Setting orientation",Protocol.Tlv(47,(byte)Rotation.SelectedIndex));
    async void PlaySlot(object s,RoutedEventArgs e)=>await Command("Playing selected program",Protocol.Tlv(24,2,SelectedSlot,0,0,255,255));
    async void PlayAll(object s,RoutedEventArgs e)=>await Command("Playing saved programs",Protocol.Tlv(54,0,255));
    async void PausePlayback(object s,RoutedEventArgs e)=>await Command("Pausing playback",Protocol.Tlv(24,1,0,255));
    async void ResumePlayback(object s,RoutedEventArgs e)=>await Command("Resuming playback",Protocol.Tlv(24,0,0,255));
    async void ShowClock(object s,RoutedEventArgs e)=>await Run("Showing clock",async ct=> {await client.SendAsync(ContentEncoder.SetClock(DateTime.Now),2,ct);await client.SendAsync(Protocol.Tlv(51,0,0),2,ct);});
    async void StartStopwatch(object s,RoutedEventArgs e)=>await Command("Starting stopwatch",Protocol.Tlv(51,2,0));
    async void StartCountdown(object s,RoutedEventArgs e)=>await Run("Starting countdown",async ct=> {int minutes=Number(CountdownMinutes.Text,1,15359,"Minutes");await client.SendAsync(Protocol.Tlv(51,1,0,(byte)(minutes/60),(byte)(minutes%60),0),2,ct);});
    async void ShowScore(object s,RoutedEventArgs e)=>await Run("Updating scoreboard",async ct=> {int home=Number(HomeScore.Text,0,9999,"Home score"),away=Number(AwayScore.Text,0,9999,"Away score");await client.SendAsync(Protocol.Tlv(51,3,0,(byte)home,(byte)(home>>8),(byte)away,(byte)(away>>8)),2,ct);});
    async void MusicMode(object s,RoutedEventArgs e)=>await Command("Enabling panel microphone mode",Protocol.Tlv(51,4,128));
    async void ColorCycle(object s,RoutedEventArgs e)=>await Command("Starting color cycle",Protocol.Tlv(51,5,0,0,100));
    async void GameControl(object s,RoutedEventArgs e)=>await Command("Sending game control",Protocol.Tlv(48,byte.Parse((string)((Button)s).Tag)));
    async void PlayPlaylist(object s,RoutedEventArgs e)=>await Run("Setting playlist",async ct=> {
        var slots=PlaylistSlots.Text.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(x=>(byte)(Number(x,1,90,"Program slot")-1)).ToArray();
        if(slots.Length==0||slots.Length>90)throw new ArgumentException("Enter between 1 and 90 program slots.");
        await client.SendAsync(Protocol.Tlv(54,[2,0,..slots]),2,ct);PlaylistStatus.Text="Playlist accepted by the panel.";
    });
    async void ReadPlaylist(object s,RoutedEventArgs e)=>await Run("Reading playlist",async ct=> {var result=await client.QueryAsync(54,ct);PlaylistStatus.Text=result.Length>2?"Playlist entries (not a storage inventory): "+string.Join(", ",result.Skip(2).Select(x=>x+1)):"No playlist entries reported. Use Refresh slot status to inspect storage.";});
    void ContentChanged(object s,RoutedEventArgs e) {if(!ready)return;editTimer.Stop();editTimer.Start();}
    void TabChanged(object s,SelectionChangedEventArgs e) {if(!ready||e.Source!=EditorTabs)return;PreviewPanel.Visibility=EditorTabs.SelectedIndex==6?Visibility.Collapsed:Visibility.Visible;UpdatePreview();}
    void UpdatePreview() {
        if(!ready)return;
        try {
            if(EditorTabs.SelectedIndex==0) {
                artwork=RenderService.Text(Message.Text,FontChoice.SelectedItem?.ToString()??"Consolas",Number(FontSizeBox.Text,6,96,"Font size"),Bold.IsChecked==true,RenderService.ParseColor(TextColor.Text),RenderService.ParseColor(BackgroundColor.Text),ScrollText.IsChecked==true,(int)TextSpeed.Value,width,height);
                SetPreview(artwork,"Text · "+(artwork.Frames.Count>1?$"{artwork.Frames.Count} animation frames":"static image"));
            } else if(EditorTabs.SelectedIndex==1) {if(mediaPath!=null)LoadMedia();else {previewTimer.Stop();Preview.Source=null;PreviewCaption.Text="Choose a local image or GIF to preview it.";artwork=null;}}
            else if(EditorTabs.SelectedIndex==2) {artwork=new([canvas],[100],width,height);SetPreview(artwork,"Click or drag on this preview to draw. Undo restores the previous stroke.");}
        } catch(Exception ex) {artwork=null;previewTimer.Stop();PreviewCaption.Text=ex.Message;}
    }
    void SetPreview(Artwork art,string caption) {previewTimer.Stop();previewIndex=0;Preview.Source=RenderService.Bitmap(art.Frames[0],width,height);PreviewCaption.Text=caption;if(art.Frames.Count>1){previewTimer.Interval=TimeSpan.FromMilliseconds(art.Delays[0]);previewTimer.Start();}}
    void AdvancePreview() {if(artwork==null||artwork.Frames.Count<2)return;previewIndex=(previewIndex+1)%artwork.Frames.Count;Preview.Source=RenderService.Bitmap(artwork.Frames[previewIndex],width,height);previewTimer.Interval=TimeSpan.FromMilliseconds(artwork.Delays[previewIndex]);}
    void ChooseMedia(object s,RoutedEventArgs e) {var dialog=new OpenFileDialog {Filter="Images and animations|*.png;*.jpg;*.jpeg;*.bmp;*.gif",Title="Choose artwork"};if(dialog.ShowDialog()==true){mediaPath=dialog.FileName;LoadMedia();}}
    async void ChooseVideo(object s,RoutedEventArgs e) {
        var dialog=new OpenFileDialog{Filter="MP4 video|*.mp4",Title="Import a clip up to 15 seconds"};if(dialog.ShowDialog()!=true)return;
        await Run("Converting video locally",async ct=> {
            var art=await VideoImporter.ImportAsync(dialog.FileName,width,height,FitMode.SelectedIndex,new Progress<double>(p=>Progress.Value=p*100),ct);
            var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LCDPanelStudio","Media");Directory.CreateDirectory(folder);
            var bytes=RenderService.Gif(art);mediaPath=Path.Combine(folder,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))+".gif");
            await File.WriteAllBytesAsync(mediaPath,bytes,ct);artwork=art;MediaLabel.Text=Path.GetFileName(dialog.FileName)+" (converted to animation)";SetPreview(art,$"Video · {art.Frames.Count} frames at 10 fps");
        });
    }
    void MediaChanged(object s,RoutedEventArgs e) {if(ready&&mediaPath!=null)LoadMedia();}
    void LoadMedia() {try {artwork=RenderService.Media(mediaPath!,width,height,FitMode.SelectedIndex,PixelArt.IsChecked==true);MediaLabel.Text=Path.GetFileName(mediaPath);if(EditorTabs.SelectedIndex==1)SetPreview(artwork,$"{artwork.Frames.Count} frame(s) · {width} × {height} pixels");}catch(Exception ex){artwork=null;previewTimer.Stop();Preview.Source=null;PreviewCaption.Text="Unable to preview this file.";MediaLabel.Text=ex.Message;}}
    async void SendContent(object s,RoutedEventArgs e)=>await Run("Sending design",async ct=> {
        if(!client.IsConnected)throw new IOException("Connect to a panel first.");
        UpdatePreview();var art=artwork??throw new ArgumentException("Create a valid design first.");
        var resource=art.Resource();
        AppendLog(art.UsesOriginalGif?"Using original panel-sized GIF without re-encoding.":"Encoding artwork for panel dimensions.");
        AppendLog($"Uploading {art.Frames.Count} frame(s), {resource.Length:N0} bytes; {(Temporary.IsChecked==true?"temporary preview":"program "+(SelectedSlot+1))}");
        if(Temporary.IsChecked!=true)ForgetSlots();
        await client.UploadAsync(ContentEncoder.Program(resource,width,height,SelectedSlot,Temporary.IsChecked==true,stay:art.Frames.Count>1?(byte)0:(byte)3),new Progress<double>(p=>Progress.Value=p*100),ct);
        if(Temporary.IsChecked!=true)await ReadSlotsSafely(ct,[SelectedSlot]);
    });
    void DrawStart(object s,MouseButtonEventArgs e) {if(EditorTabs.SelectedIndex!=2||operation!=null)return;undo.Push((byte[])canvas.Clone());if(undo.Count>30){var keep=undo.Take(30).Reverse().ToArray();undo.Clear();foreach(var a in keep)undo.Push(a);}drawing=true;Preview.CaptureMouse();Paint(e.GetPosition(Preview));}
    void DrawMove(object s,MouseEventArgs e) {if(drawing&&e.LeftButton==MouseButtonState.Pressed)Paint(e.GetPosition(Preview));}
    void DrawEnd(object s,MouseButtonEventArgs e) {drawing=false;Preview.ReleaseMouseCapture();}
    void Paint(Point point) {
        try {
            double scale=Math.Min(Preview.ActualWidth/width,Preview.ActualHeight/height);if(scale<=0)return;
            int x=(int)Math.Floor((point.X-(Preview.ActualWidth-width*scale)/2)/scale),y=(int)Math.Floor((point.Y-(Preview.ActualHeight-height*scale)/2)/scale);
            if(x<0||x>=width||y<0||y>=height)return;
            var c=RenderService.ParseColor(BrushColor.Text);int p=(y*width+x)*3;canvas[p]=c.R;canvas[p+1]=c.G;canvas[p+2]=c.B;Preview.Source=RenderService.Bitmap(canvas,width,height);
        }catch(Exception ex){PreviewCaption.Text=ex.Message;}
    }
    void ClearCanvas(object s,RoutedEventArgs e) {undo.Push((byte[])canvas.Clone());Array.Clear(canvas);UpdatePreview();}
    void UndoDrawing(object s,RoutedEventArgs e) {if(undo.TryPop(out var old))canvas=old;UpdatePreview();}
    void ExportPng(object s,RoutedEventArgs e) {var dialog=new SaveFileDialog{Filter="PNG image|*.png",FileName="panel-art.png"};if(dialog.ShowDialog()!=true)return;var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(RenderService.Bitmap(canvas,width,height)));using var file=File.Create(dialog.FileName);encoder.Save(file);}
    public sealed class ProjectData {
        public int Version {get;set;}=1;public int Width{get;set;}=96;public int Height{get;set;}=20;public string Text{get;set;}="HELLO";public string Font{get;set;}="Consolas";public string Size{get;set;}="16";public string Color{get;set;}="#54F5CD";public string Background{get;set;}="#000000";public bool Bold{get;set;}=true;public bool Scroll{get;set;}=true;public int Speed{get;set;}=5;public int Tab{get;set;}public byte[]? Drawing{get;set;}public byte[]? Media{get;set;}public string MediaExtension{get;set;}=".png";public int Fit{get;set;}public bool PixelArt{get;set;}public string Playlist{get;set;}="1,2,3";
    }
    void SaveProject(object s,RoutedEventArgs e) {
        if(operation!=null)return;
        try {var dialog=new SaveFileDialog{Filter="LCD Panel project|*.lcdpanel",FileName="My panel design.lcdpanel"};if(dialog.ShowDialog()!=true)return;
            var data=CaptureProject();
            var temporary=dialog.FileName+".tmp";File.WriteAllText(temporary,JsonSerializer.Serialize(data,new JsonSerializerOptions{WriteIndented=true}));File.Move(temporary,dialog.FileName,true);Status.Text="Project saved with embedded artwork.";
        }catch(Exception ex){Status.Text=ex.Message;}
    }
    ProjectData CaptureProject() {
            if(mediaPath!=null && new FileInfo(mediaPath).Length>30_000_000)throw new ArgumentException("Artwork exceeds the 30 MB project limit.");
            return new ProjectData {Width=width,Height=height,Text=Message.Text,Font=FontChoice.SelectedItem?.ToString()??"Consolas",Size=FontSizeBox.Text,Color=TextColor.Text,Background=BackgroundColor.Text,Bold=Bold.IsChecked==true,Scroll=ScrollText.IsChecked==true,Speed=(int)TextSpeed.Value,Tab=EditorTabs.SelectedIndex,Drawing=canvas,Media=mediaPath==null?null:File.ReadAllBytes(mediaPath),MediaExtension=Path.GetExtension(mediaPath??".png"),Fit=FitMode.SelectedIndex,PixelArt=PixelArt.IsChecked==true,Playlist=PlaylistSlots.Text};
    }
    void OpenProject(object s,RoutedEventArgs e) {
        if(operation!=null)return;
        try {var dialog=new OpenFileDialog{Filter="LCD Panel project|*.lcdpanel"};if(dialog.ShowDialog()!=true)return;
            LoadProjectFile(dialog.FileName);
        }catch(Exception ex){ready=true;Status.Text=ex.Message;}
    }
    void LoadProjectFile(string file) {
            if(new FileInfo(file).Length>45_000_000)throw new ArgumentException("Project exceeds 45 MB.");
            var data=JsonSerializer.Deserialize<ProjectData>(File.ReadAllText(file))??throw new InvalidDataException("Invalid project");
            if(data.Version!=1||data.Width<1||data.Width>512||data.Height<1||data.Height>512)throw new InvalidDataException("Unsupported project format or dimensions.");
            if(client.IsConnected&&(data.Width!=width||data.Height!=height))throw new InvalidDataException("This project has a different pixel size. Disconnect to edit it offline.");
            if(data.Drawing?.Length!=data.Width*data.Height*3)throw new InvalidDataException("Invalid drawing size.");
            if(data.Media is {Length:>30_000_000})throw new InvalidDataException("Embedded artwork exceeds 30 MB.");
            if(data.Media!=null&&!new[]{".png",".jpg",".jpeg",".bmp",".gif"}.Contains(data.MediaExtension.ToLowerInvariant()))throw new InvalidDataException("Unsupported image type.");
            ready=false;width=data.Width;height=data.Height;canvas=data.Drawing;undo.Clear();Message.Text=data.Text;FontChoice.SelectedItem=data.Font;FontSizeBox.Text=data.Size;TextColor.Text=data.Color;BackgroundColor.Text=data.Background;Bold.IsChecked=data.Bold;ScrollText.IsChecked=data.Scroll;TextSpeed.Value=data.Speed;FitMode.SelectedIndex=Math.Clamp(data.Fit,0,2);PixelArt.IsChecked=data.PixelArt;PlaylistSlots.Text=data.Playlist;
            mediaPath=null;
            if(data.Media!=null) {var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LCDPanelStudio","Media");Directory.CreateDirectory(folder);mediaPath=Path.Combine(folder,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data.Media))+data.MediaExtension);File.WriteAllBytes(mediaPath,data.Media);}
            EditorTabs.SelectedIndex=Math.Clamp(data.Tab,0,6);PreviewPanel.Visibility=EditorTabs.SelectedIndex==6?Visibility.Collapsed:Visibility.Visible;SizeLabel.Text=$"{width} × {height} pixels · {(client.IsConnected?"connected":"offline")}";ready=true;UpdatePreview();Status.Text="Project opened.";
    }
    void SaveLog(object s,RoutedEventArgs e) {var dialog=new SaveFileDialog{Filter="Text log|*.txt",FileName="LCDPanel-diagnostics.txt"};if(dialog.ShowDialog()==true)File.WriteAllText(dialog.FileName,log.ToString());}
    void ShowHelp(object s,RoutedEventArgs e)=>MessageBox.Show("1. Power the panel by USB-C. Enable Bluetooth on this PC.\n2. Close any phone app connected to the panel. Scan, select, and connect.\n3. Create text, choose an image/GIF, or draw on the preview.\n4. Send with Temporary preview selected to try it without replacing a normal program.\n5. To keep a design, select a program slot and clear Temporary preview. Sending replaces that slot.\n6. Use Play slot, Play all, or Playlist to choose playback.\n\nProjects include artwork and can be saved locally. Clock and other device modes run without the PC. Temporary previews repeat up to 65,535 cycles or until another mode is selected/power is removed.\n\nIf a transfer fails, reconnect and send the whole design again. Cancellation stops further packets; it cannot roll back packets already accepted.\n\nThis is an independent Windows controller, not the manufacturer's application. Hardware-specific tools may vary by firmware.","LCD Panel Studio — getting started",MessageBoxButton.OK,MessageBoxImage.Information);
    void WindowClosing(object? s,CancelEventArgs e) {if(operation!=null){operation.Cancel();e.Cancel=true;Status.Text="Stopping the current operation. Close again when it finishes.";return;}previewTimer.Stop();editTimer.Stop();client.Dispose();}
}


