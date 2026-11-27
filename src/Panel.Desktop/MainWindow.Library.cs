using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Panel.Desktop;
public partial class MainWindow
{
    IReadOnlyList<LibraryAsset> library=[];
    int libraryPage;
    const int LibraryPageSize=24;
    void ReloadLibrary(object? sender,RoutedEventArgs? e)
    {
        try {library=ArtworkLibrary.Load(ArtworkLibrary.Folder);libraryPage=0;ShowLibraryPage();}
        catch(Exception ex){LibraryStatus.Text="Could not read the library: "+ex.Message;}
    }
    void LibraryFilterChanged(object sender,RoutedEventArgs e) {if(!ready)return;libraryPage=0;ShowLibraryPage();}
    void PreviousLibraryPage(object s,RoutedEventArgs e){libraryPage=Math.Max(0,libraryPage-1);ShowLibraryPage();}
    void NextLibraryPage(object s,RoutedEventArgs e){libraryPage++;ShowLibraryPage();}
    void OpenLibraryFolder(object s,RoutedEventArgs e)
    {
        try {Directory.CreateDirectory(ArtworkLibrary.Folder);Process.Start(new ProcessStartInfo {FileName=ArtworkLibrary.Folder,UseShellExecute=true});}
        catch(Exception ex){LibraryStatus.Text=ex.Message;}
    }
    void ShowLibraryPage()
    {
        var matches=ArtworkLibrary.Filter(library,LibrarySearch.Text,LibraryKind.SelectedIndex);
        int pages=Math.Max(1,(matches.Count+LibraryPageSize-1)/LibraryPageSize);
        libraryPage=Math.Clamp(libraryPage,0,pages-1);
        LibraryCards.Children.Clear();
        foreach(var asset in matches.Skip(libraryPage*LibraryPageSize).Take(LibraryPageSize)) {
            var content=new StackPanel();
            var preview=new Image {Height=52,Width=210,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,0,8)};
            RenderOptions.SetBitmapScalingMode(preview,BitmapScalingMode.NearestNeighbor);
            try {
                var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth=240;bitmap.UriSource=new Uri(asset.ThumbnailPath);bitmap.EndInit();bitmap.Freeze();preview.Source=bitmap;
            } catch {preview.ToolTip="Thumbnail unavailable. Use image to try opening the original.";}
            content.Children.Add(preview);
            content.Children.Add(new TextBlock {Text=asset.Title,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap,ToolTip=asset.Title});
            content.Children.Add(new TextBlock {Text=asset.Detail,FontSize=11,Margin=new Thickness(0,5,0,5)});
            content.Children.Add(new TextBlock {Text="Load into editor →",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,6,0,0)});
            var card=new Button {Content=content,Tag=asset,Width=236,Padding=new Thickness(12),Margin=new Thickness(0,0,10,10),Background=new SolidColorBrush(Color.FromRgb(24,39,57)),ToolTip="Click to load this artwork into the editor"};
            System.Windows.Automation.AutomationProperties.SetName(card,"Load "+asset.Title);
            card.Click+=UseLibraryAsset;
            LibraryCards.Children.Add(card);
        }
        LibraryPrevious.IsEnabled=libraryPage>0;LibraryNext.IsEnabled=libraryPage<pages-1;
        LibraryStatus.Text=library.Count==0?"Your collection is empty. Click Download artwork to get the shared collection from GitHub.":matches.Count==0?"No matching artwork. Clear the search or change the filter.":$"{matches.Count:N0} matches · Page {libraryPage+1} of {pages} · {library.Count:N0} local assets";
        LibraryScroll.ScrollToTop();
    }
    void UseLibraryAsset(object sender,RoutedEventArgs e)
    {
        var asset=(LibraryAsset)((Button)sender).Tag;
        mediaPath=asset.FullPath;
        EditorTabs.SelectedIndex=1;
        Status.Text=artwork==null?"Unable to open this artwork. See the image editor for details.":$"Loaded {asset.Title}. Preview it, then send when ready.";
    }
}
