using SunshineApp.ViewModels;

namespace SunshineApp.Views;

public partial class ListingListPage : ContentPage
{
    public ListingListPage(ListingListViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ListingListViewModel vm) await vm.LoadCommand.ExecuteAsync(null);
    }
}
