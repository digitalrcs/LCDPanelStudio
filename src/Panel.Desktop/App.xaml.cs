using System;
using System.IO;
using System.Windows;

namespace Panel.Desktop;
public partial class App : Application
{
    readonly System.Threading.Mutex installerMutex=new(false,"DigitalRCS.LCDPanelStudio");
    protected override void OnExit(ExitEventArgs e) {installerMutex.Dispose();base.OnExit(e);}
    public App() { DispatcherUnhandledException+=(_,e)=> {MessageBox.Show(e.Exception.Message,"LCD Panel Studio",MessageBoxButton.OK,MessageBoxImage.Error);e.Handled=true;}; }
}
