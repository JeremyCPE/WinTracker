using Microsoft.Extensions.Time.Testing;
using WinTracker.Database;
using WinTracker.Models;
using WinTracker.Services;
using Xunit;

namespace WinTracker.Tests.Services;

public sealed class TrackingServiceTests : IDisposable
{
    private sealed class FakeForeground : IForegroundApplicationProvider
    {
        public string? Name { get; set; }
        public int Calls;

        public ForegroundApplication? GetCurrent()
        {
            Interlocked.Increment(ref Calls);
            return Name is null ? null : new(new ProcessInfo(1, Name), $@"C:\{Name}.exe");
        }
    }

    private readonly TemporaryFolder _folder = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeForeground _foreground = new();
    private readonly JsonDatabase _database;
    private readonly TrackingService _tracking;

    public TrackingServiceTests()
    {
        _database = new JsonDatabase(_folder.Path, _time);
        _tracking = new TrackingService(_database, _foreground, _time);
    }

    public void Dispose() => _folder.Dispose();

    private async Task Tick(string? name, double secondsSincePreviousTick = 1)
    {
        _time.Advance(TimeSpan.FromSeconds(secondsSincePreviousTick));
        _foreground.Name = name;
        await _tracking.TickAsync();
    }

    private async Task<double> Seconds(string name)
        => (await _tracking.LoadAsync()).List.Single(a => a.ProcessInfo.ProcessName == name).TimeElapsed.TotalSeconds;

    [Fact]
    public async Task The_measured_time_is_counted_not_the_number_of_ticks()
    {
        await Tick("Editor");
        for (int i = 0; i < 10; i++) await Tick("Editor", 1.25);

        Assert.Equal(12.5, await Seconds("Editor"));
    }

    [Fact]
    public async Task Time_goes_to_the_application_that_was_in_front()
    {
        await Tick("Editor");
        await Tick("Editor");
        await Tick("Browser");
        await Tick("Browser", 3);
        await Tick("Editor");

        Assert.Equal(2, await Seconds("Editor"));
        Assert.Equal(4, await Seconds("Browser"));
    }

    [Fact]
    public async Task Only_the_application_in_front_is_running()
    {
        await Tick("Editor");
        await Tick("Browser");
        ApplicationInfos applications = await _tracking.LoadAsync();
        Assert.Equal(State.Stopped, applications.List[0].State);
        Assert.Equal(State.Running, applications.List[1].State);

        await Tick(null);
        Assert.All(applications.List, a => Assert.Equal(State.Stopped, a.State));
    }

    [Fact]
    public async Task Time_without_a_readable_application_is_not_counted()
    {
        await Tick("Editor");
        await Tick(null);
        await Tick(null);
        await Tick("Editor");
        await Tick("Editor");

        Assert.Equal(2, await Seconds("Editor"));
    }

    [Fact]
    public async Task Sleep_is_not_counted()
    {
        await Tick("Editor");
        await Tick("Editor");
        await Tick("Editor", 8 * 3600 - 1);
        await Tick("Editor");

        Assert.Equal(2, await Seconds("Editor"));
    }

    [Fact]
    public async Task A_new_day_starts_a_new_file_and_a_new_count()
    {
        _time.SetUtcNow(new DateTimeOffset(2026, 3, 10, 23, 59, 57, TimeSpan.Zero));
        await Tick("Editor"); // 23:59:58
        await Tick("Editor"); // 23:59:59
        await Tick("Editor"); // 00:00:00
        await Tick("Editor"); // 00:00:01
        await _tracking.SaveAsync();

        Assert.Equal(2, Assert.Single(await _database.LoadAsync(new DateOnly(2026, 3, 10))).TimeElapsed.TotalSeconds);
        ApplicationInfo today = Assert.Single(await _database.LoadAsync(new DateOnly(2026, 3, 11)));
        Assert.Equal(1, today.TimeElapsed.TotalSeconds);
        Assert.Equal(new DateOnly(2026, 3, 11), today.DateOnly);
    }

    [Fact]
    public async Task A_restart_continues_the_day()
    {
        await Tick("Editor");
        await Tick("Editor", 4);
        await _tracking.SaveAsync();

        FakeForeground foreground = new() { Name = "Editor" };
        TrackingService restarted = new(_database, foreground, _time);
        await restarted.TickAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        await restarted.TickAsync();

        Assert.Equal(5, Assert.Single((await restarted.LoadAsync()).List).TimeElapsed.TotalSeconds);
    }

    [Fact]
    public async Task Two_pages_share_the_same_list()
        => Assert.Same(await _tracking.LoadAsync(), await _tracking.LoadAsync());

    [Fact]
    public async Task Saving_before_loading_does_not_erase_the_day()
    {
        await Tick("Editor");
        await _tracking.SaveAsync();

        await new TrackingService(_database, _foreground, _time).SaveAsync();

        Assert.Single(await _database.LoadAsync(new DateOnly(2026, 3, 10)));
    }

    [Fact]
    public async Task The_day_is_saved_every_ten_seconds()
    {
        await Tick("Editor"); // Starts the clock.
        for (int i = 0; i < 9; i++) await Tick("Editor");
        Assert.False(Directory.Exists(_folder.Logs));

        await Tick("Editor");
        Assert.Single(Directory.GetFiles(_folder.Logs));
    }

    [Fact]
    public async Task An_unreadable_application_does_not_make_the_loop_spin()
    {
        using CancellationTokenSource stop = new();
        TrackingService realTime = new(new JsonDatabase(_folder.Path, TimeProvider.System), _foreground, TimeProvider.System);

        Task run = realTime.RunAsync(stop.Token);
        await Task.Delay(1500);
        stop.Cancel();
        await run;

        Assert.InRange(_foreground.Calls, 1, 3);
    }
}
