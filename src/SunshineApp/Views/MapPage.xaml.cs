using SunshineApp.ViewModels;

namespace SunshineApp.Views;

public partial class MapPage : ContentPage
{
    public MapPage(MapViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        AmapWebView.Navigating += OnWebViewNavigating;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is MapViewModel vm) await vm.LocateCommand.ExecuteAsync(null);
    }

    private void OnWebViewNavigating(object? sender, WebNavigatingEventArgs e)
    {
        if (BindingContext is MapViewModel vm && vm.HandleWebViewNavigation(new Uri(e.Url)))
            e.Cancel = true; // sunshine:// 回调已消费，阻止 WebView 真跳转
    }
}
