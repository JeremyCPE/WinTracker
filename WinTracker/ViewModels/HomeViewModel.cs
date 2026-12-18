using CommunityToolkit.Mvvm.ComponentModel;
using WinTracker.Database;
using WinTracker.Models;
using WinTracker.Services;

namespace WinTracker.ViewModels
{
    public partial class HomeViewModel : ViewModel
    {
        private readonly ITrackingService _trackingService;

        [ObservableProperty]
        private ApplicationInfos _applicationInfos = new();

        public HomeViewModel(IDatabaseConnection database, ITrackingService tracking)
        {
            _trackingService = tracking;
            database.DeleteOldFile();

            StartTracking();
        }

        private async void StartTracking()
        {
            ApplicationInfos = await _trackingService.LoadAsync();
            await _trackingService.RunAsync();
        }
    }
}
