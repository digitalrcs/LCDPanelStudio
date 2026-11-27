using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Panel.Desktop;
public partial class MainWindow
{
    AppRelease? availableRelease;
    bool checkingUpdate;
    static string DataFolder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LCDPanelStudio");
    static string RecoveryFile=>Path.Combine(DataFolder,"pending-update.lcdpanel");
    static string NoUpdateCheckFile=>Path.Combine(DataFolder,"disable-update-check");
    async void StartOnlineServices(object sender,RoutedEventArgs e)
    {
        if(File.Exists(RecoveryFile)) {
            try {LoadProjectFile(RecoveryFile);File.Move(RecoveryFile,Path.Combine(DataFolder,"last-update-recovery.lcdpanel"),true);Status.Text="Restored your design after the update.";}
            catch(Exception ex){ready=true;AppendLog("Update recovery: "+ex.Message);Status.Text="Your recovery file was kept, but could not be reopened. Open it from the app data folder.";}
        }
        if(!File.Exists(NoUpdateCheckFile))await CheckLatest(false);
    }
    async Task<string> CheckLatest(bool manual)
    {
        if(checkingUpdate)return "An update check is already running.";
        checkingUpdate=true;
        try {
            var release=await ReleaseService.LatestAsync(CancellationToken.None);
            availableRelease=release.Version>ReleaseService.CurrentVersion?release:null;
            UpdatesButton.Content=availableRelease==null?"Updates":"Update available";
            return availableRelease==null?$"No newer version is available ({ReleaseService.CurrentVersion.ToString(3)}).":$"Version {release.Version.ToString(3)} is available.";
        } catch(Exception ex) {if(manual)AppendLog("Update check: "+ex.Message);return "We couldn't check for updates. Check your internet connection and try again. You can keep using the app offline.";}
        finally {checkingUpdate=false;}
    }
    async void DownloadArtwork(object sender,RoutedEventArgs e)
    {
        await Run("Downloading artwork",async ct=> {
            var asset=await ReleaseService.ArtworkAsync(ct);
            string zip=await ReleaseService.DownloadAsync(asset,new Progress<double>(p=>Progress.Value=p*85),ct);
            Status.Text="Verifying and installing artwork…";
            int count=await Task.Run(()=>ArtworkPack.Install(zip,ArtworkPack.LibraryRoot,ct),ct);
            ReloadLibrary(null,null);Progress.Value=100;AppendLog($"Installed artwork pack: {count:N0} assets. Previous artwork folders were preserved.");
        });
    }
    void ShowUpdates(object sender,RoutedEventArgs e)
    {
        if(operation!=null){Status.Text="Finish or cancel the current operation before updating.";return;}
        var window=new Window {Title="LCD Panel Studio — Updates",Owner=this,Width=570,Height=400,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=new SolidColorBrush(Color.FromRgb(11,20,34)),Foreground=Brushes.White};
        var layout=new StackPanel {Margin=new Thickness(24)};window.Content=layout;
        layout.Children.Add(new TextBlock {Text=$"LCD Panel Studio {ReleaseService.CurrentVersion.ToString(3)}",FontSize=22,FontWeight=FontWeights.SemiBold});
        var message=new TextBlock {Text=availableRelease==null?"Check GitHub for the latest Windows version.":$"Version {availableRelease.Version.ToString(3)} is available.",Margin=new Thickness(0,16,0,12)};layout.Children.Add(message);
        var automatic=new CheckBox {Content="Check for updates when the app opens",IsChecked=!File.Exists(NoUpdateCheckFile)};layout.Children.Add(automatic);
        automatic.Click+=(_,_)=> {try {Directory.CreateDirectory(DataFolder);if(automatic.IsChecked==true)File.Delete(NoUpdateCheckFile);else File.WriteAllText(NoUpdateCheckFile,"disabled");}catch(Exception ex){message.Text=ex.Message;}};
        layout.Children.Add(new TextBlock {Text="Installing saves a recovery copy of your design, closes the app, and reopens it after setup. Artwork and projects are kept. Portable copies install the standard Windows version; their original folder is kept.",Margin=new Thickness(0,8,0,16)});
        var buttons=new WrapPanel();layout.Children.Add(buttons);
        var check=new Button {Content="Check now"};var install=new Button {Content="Install update",IsEnabled=availableRelease!=null};var cancel=new Button {Content="Cancel download",IsEnabled=false};buttons.Children.Add(check);buttons.Children.Add(install);buttons.Children.Add(cancel);
        check.Click+=async (_,_)=>{check.IsEnabled=false;message.Text="Checking GitHub…";message.Text=await CheckLatest(true);check.IsEnabled=true;install.IsEnabled=availableRelease!=null;};
        cancel.Click+=(_,_)=>operation?.Cancel();
        bool installing=false;
        window.Closing+=(_,args)=> {if(installing){operation?.Cancel();args.Cancel=true;message.Text="Cancelling download…";}};
        install.Click+=async (_,_)=> {
            if(availableRelease==null)return;
            installing=true;check.IsEnabled=install.IsEnabled=false;cancel.IsEnabled=true;bool launched=false;
            await Run("Downloading application update",async ct=> {
                string installer=await ReleaseService.DownloadAsync(availableRelease.Installer,new Progress<double>(p=> {Progress.Value=p*100;message.Text=$"Downloading update… {p:P0}";}),ct);
                ct.ThrowIfCancellationRequested();Directory.CreateDirectory(DataFolder);
                var recovery=JsonSerializer.Serialize(CaptureProject());string temp=RecoveryFile+".tmp";await File.WriteAllTextAsync(temp,recovery,ct);File.Move(temp,RecoveryFile,true);
                var start=new ProcessStartInfo(installer){UseShellExecute=true};
                start.ArgumentList.Add("/SILENT");start.ArgumentList.Add("/SP-");start.ArgumentList.Add("/NORESTART");start.ArgumentList.Add("/RESTARTAPP=1");
                // Registered installations are upgraded by Inno Setup. A portable copy
                // deliberately installs to the normal per-user location instead.
                if(File.Exists(Path.Combine(AppContext.BaseDirectory,"unins000.exe")))start.ArgumentList.Add("/DIR="+AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
                _ = Process.Start(start)??throw new IOException("Windows could not start the installer.");launched=true;
            });
            installing=false;cancel.IsEnabled=false;check.IsEnabled=true;install.IsEnabled=availableRelease!=null;
            if(launched){window.Close();Close();}else message.Text=Status.Text;
        };
        window.ShowDialog();
    }
}

