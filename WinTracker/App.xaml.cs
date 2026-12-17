// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.


using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Diagnostics;
using System.IO;
using System.Windows;
using WinTracker.Communication;
using WinTracker.Database;
using WinTracker.Models;
using WinTracker.Services;
using Wpf.Ui;
using Wpf.Ui.Appearance;

namespace WinTracker;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App
{
    // The.NET Generic Host provides dependency injection, configuration, logging, and other services.
    // https://docs.microsoft.com/dotnet/core/extensions/generic-host
    // https://docs.microsoft.com/dotnet/core/extensions/dependency-injection
    // https://docs.microsoft.com/dotnet/core/extensions/configuration
    // https://docs.microsoft.com/dotnet/core/extensions/logging
    private static readonly IHost _host = Host.CreateDefaultBuilder()
        .ConfigureAppConfiguration(c =>
        {
            string basePath =
                Path.GetDirectoryName(AppContext.BaseDirectory)
                ?? throw new DirectoryNotFoundException(
                    "Unable to find the base directory of the application."
                );
            _ = c.SetBasePath(basePath);
        })
        .ConfigureServices(
            (context, services) =>
            {
                // App Host
                _ = services.AddHostedService<ApplicationHostService>();

                // Theme manipulation
                _ = services.AddSingleton<IThemeService, ThemeService>();

                // TaskBar manipulation
                _ = services.AddSingleton<ITaskBarService, TaskBarService>();

                // Tracking and storage
                _ = services.AddSingleton(TimeProvider.System);
                _ = services.AddSingleton<IForegroundApplicationProvider, ForegroundApplicationProvider>();
                _ = services.AddSingleton<ITrackingService, TrackingService>();
                _ = services.AddSingleton<IDatabaseConnection>(_ => new JsonDatabase());

                // Service containing navigation, same as INavigationWindow... but without window
                _ = services.AddSingleton<INavigationService, NavigationService>();

                // Main window with navigation
                _ = services.AddSingleton<INavigationWindow, Views.MainWindow>();
                _ = services.AddSingleton<ViewModels.MainWindowViewModel>();

                // Views and ViewModels
                _ = services.AddSingleton<Views.Dashboard>();
                _ = services.AddSingleton<ViewModels.DashboardViewModel>();
                _ = services.AddSingleton<Views.Home>();
                _ = services.AddSingleton<ViewModels.HomeViewModel>();
                _ = services.AddSingleton<Views.Settings>();
                _ = services.AddSingleton<ViewModels.SettingsViewModel>();
            }
        )
        .Build();

    /// <summary>
    /// Gets services.
    /// </summary>
    public static IServiceProvider Services
    {
        get { return _host.Services; }
    }

    /// <summary>
    /// Occurs when the application is loading.
    /// </summary>
    private async void OnStartup(object sender, StartupEventArgs e)
    {
        await _host.StartAsync();

        UserSettings? settings = await Services.GetRequiredService<IDatabaseConnection>().LoadUserSettingsAsync();
        if (settings?.Theme is Theme.Dark) ApplicationThemeManager.Apply(ApplicationTheme.Dark);
    }

    /// <summary>
    /// Occurs when the application is closing.
    /// </summary>
    private void OnExit(object sender, ExitEventArgs e)
    {
        // Wait here: the process ends when this method returns, and the last seconds would be lost.
        Task.Run(async () =>
        {
            try
            {
                await Services.GetRequiredService<ITrackingService>().SaveAsync();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"[ERR] The last seconds were not saved, {ex.Message}");
            }
            await _host.StopAsync();
        }).GetAwaiter().GetResult();

        _host.Dispose();
    }
}
