using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.VisualElements;
using SkiaSharp;
using WinTracker.Database;
using WinTracker.Models;
using WinTracker.Services;
using WinTracker.Utils;

namespace WinTracker.ViewModels
{
    public partial class DashboardViewModel(IDatabaseConnection database, ITrackingService tracking) : ViewModel
    {
        [ObservableProperty]
        private DateTime _toDate = DateTime.Today;

        [ObservableProperty]
        private DateTime _fromDate = DateTime.Today;

        [ObservableProperty]
        private IEnumerable<ISeries> _series = [];

        public LabelVisual Title { get; } = new() { Text = "Time used (minutes)" };

        /// <summary>Show the current figures each time the page is opened.</summary>
        public override async void OnNavigatedTo() => await ApplyDate();

        [RelayCommand]
        private async Task ApplyDate()
        {
            try
            {
                // Today is saved every few seconds only: write it first, the files are then up to date.
                await tracking.SaveAsync();
                List<ApplicationInfo> applications = await database.LoadManyAsync(
                    DateOnly.FromDateTime(FromDate), DateOnly.FromDateTime(ToDate));
                Series = applications.OrderByDescending(a => a.TimeElapsed).Select(ToSlice).ToArray();
            }
            catch (Exception ex) when (ex is GetManyFilesException or System.IO.IOException or UnauthorizedAccessException)
            {
                Series = [];
            }
        }

        // The name is taken from the application itself: a counter shared between two loads gave it to another slice.
        private static ISeries ToSlice(ApplicationInfo application) => new PieSeries<double>
        {
            Name = application.ProcessInfo.ProcessName,
            Values = [Math.Round(application.TimeElapsed.TotalMinutes, 1)],
            DataLabelsPosition = LiveChartsCore.Measure.PolarLabelsPosition.Outer,
            DataLabelsPaint = new SolidColorPaint(new SKColor(30, 30, 30)),
        };
    }
}
