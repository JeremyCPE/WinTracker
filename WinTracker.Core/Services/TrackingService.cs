using System.Diagnostics;
using WinTracker.Database;
using WinTracker.Models;

namespace WinTracker.Services
{
    public class TrackingService(IDatabaseConnection connection, IForegroundApplicationProvider foreground, TimeProvider time) : ITrackingService
    {
        public static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

        public static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(10);

        /// <summary>
        /// A longer gap between two ticks means that the computer was asleep: that time is not counted.
        /// </summary>
        public static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(5);

        private readonly ApplicationInfos _applicationInfos = new();
        private Task<ApplicationInfos>? _loading;

        private DateOnly _day;
        private ApplicationInfo? _current;
        private long _lastTick;
        private long _lastSave;

        public Task<ApplicationInfos> LoadAsync() => _loading ??= LoadTodayAsync();

        private async Task<ApplicationInfos> LoadTodayAsync()
        {
            _day = Today();
            foreach (ApplicationInfo application in await connection.LoadAsync(_day))
            {
                _applicationInfos.List.Add(application);
            }
            _lastTick = _lastSave = time.GetTimestamp();
            return _applicationInfos;
        }

        public async Task RunAsync(CancellationToken cancellationToken = default)
        {
            await LoadAsync();
            using PeriodicTimer timer = new(TickInterval, time);
            try
            {
                do
                {
                    try
                    {
                        await TickAsync();
                    }
                    catch (Exception ex)
                    {
                        // One failed tick, for example a locked file, must not stop the tracking.
                        Debug.WriteLine($"[ERR] An exception has been thrown, {ex.Message}");
                    }
                }
                while (await timer.WaitForNextTickAsync(cancellationToken));
            }
            catch (OperationCanceledException)
            {
                // Normal end.
            }
        }

        /// <summary>
        /// Give the time measured since the previous tick to the application that was in front then,
        /// and look at which one is in front now.
        /// </summary>
        public async Task TickAsync()
        {
            await LoadAsync();
            ForegroundApplication? seen = await Task.Run(foreground.GetCurrent);

            long now = time.GetTimestamp();
            TimeSpan elapsed = time.GetElapsedTime(_lastTick, now);
            _lastTick = now;
            if (elapsed <= MaxGap) _current?.AddTime(elapsed);

            if (Today() != _day) await StartNewDayAsync();

            SetCurrent(seen);

            if (time.GetElapsedTime(_lastSave, now) >= SaveInterval)
            {
                _lastSave = now;
                await SaveAsync();
            }
        }

        public Task SaveAsync()
            => _loading is { IsCompletedSuccessfully: true }
                ? connection.SaveAsync(_day, _applicationInfos.List)
                : Task.CompletedTask; // Nothing loaded yet: saving would erase the day.

        private async Task StartNewDayAsync()
        {
            Task saved = SaveAsync();
            _day = Today();
            _current = null;
            _applicationInfos.List.Clear();
            await saved;
        }

        private void SetCurrent(ForegroundApplication? seen)
        {
            ApplicationInfo? next = null;
            if (seen is not null)
            {
                next = _applicationInfos.List.FirstOrDefault(d => d.Match(seen.Process));
                if (next is null)
                {
                    next = new ApplicationInfo(seen.Process, seen.FileName, _day);
                    _applicationInfos.List.Add(next);
                }
            }
            if (next != _current) _current?.Stop();
            next?.Start();
            _current = next;
        }

        private DateOnly Today() => DateOnly.FromDateTime(time.GetLocalNow().DateTime);
    }
}
