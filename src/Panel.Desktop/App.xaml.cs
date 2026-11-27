using System;
using System.IO;
using System.Windows;

namespace Panel.Desktop;
public partial class App : Application
{
    public App() { DispatcherUnhandledException+=(_,e)=> {MessageBox.Show(e.Exception.Message,"LCD Panel Studio",MessageBoxButton.OK,MessageBoxImage.Error);e.Handled=true;}; }
}
