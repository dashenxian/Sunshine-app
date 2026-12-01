using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SunCalc.Core;
using SunshineApp.Services;

namespace SunshineApp.ViewModels;

/// <summary>房源/种植区列表（PRD 10 首页）。每套房显示冬至日与大寒日关键指标摘要。</summary>
public partial class ListingListViewModel : ObservableObject
{
    private readonly IDataService _data;

    [ObservableProperty] private ObservableCollection<Listing> _listings = new();
    [ObservableProperty] private bool _isBusy;

    public ListingListViewModel(IDataService data) => _data = data;

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsBusy = true;
        try { Listings = new ObservableCollection<Listing>(await _data.GetListingsAsync()); }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task AddListingAsync()
    {
        var listing = new Listing { Name = "新房源" };
        await _data.SaveListingAsync(listing);
        await LoadAsync();
        await Shell.Current.GoToAsync($"observation?listingId={listing.Id}");
    }

    [RelayCommand]
    private async Task OpenListingAsync(Listing listing)
        => await Shell.Current.GoToAsync($"observation?listingId={listing.Id}");

    [RelayCommand]
    private async Task CompareAsync()
        => await Shell.Current.GoToAsync("comparison");
}
