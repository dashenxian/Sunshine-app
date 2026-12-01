using SunshineApp.ViewModels;

namespace SunshineApp.Views;

public partial class ComparisonPage : ContentPage
{
    public ComparisonPage(ComparisonViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ComparisonViewModel vm) await vm.LoadCommand.ExecuteAsync(null);
    }
}
