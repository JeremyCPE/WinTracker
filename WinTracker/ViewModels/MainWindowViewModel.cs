using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using Wpf.Ui.Controls;

namespace WinTracker.ViewModels
{
    public partial class MainWindowViewModel : ViewModel
    {
        [ObservableProperty]
        private string _applicationTitle = "WinTracker";

        [ObservableProperty]
        private ObservableCollection<object> _navigationItems =
        [
            new NavigationViewItem()
            {
                Content = "Home",
                Icon = new SymbolIcon { Symbol = SymbolRegular.Home24 },
                TargetPageType = typeof(Views.Home)
            },
            new NavigationViewItem()
            {
                Content = "Dashboard",
                Icon = new SymbolIcon { Symbol = SymbolRegular.DataHistogram24 },
                TargetPageType = typeof(Views.Dashboard)
            },
        ];

        [ObservableProperty]
        private ObservableCollection<object> _navigationFooter =
        [
            new NavigationViewItem()
            {
                Content = "Settings",
                Icon = new SymbolIcon { Symbol = SymbolRegular.Settings24 },
                TargetPageType = typeof(Views.Settings)
            },
        ];
    }
}
