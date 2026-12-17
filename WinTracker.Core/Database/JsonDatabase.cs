using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using WinTracker.Dtos;
using WinTracker.Models;
using WinTracker.Utils;

namespace WinTracker.Database
{
    /// <summary>
    /// One JSON file per day in "logs", and one settings file, under %APPDATA%\WinTracker.
    /// </summary>
    public class JsonDatabase : IDatabaseConnection
    {
        private const string DayFormat = "yyyyMMdd";
        private const string DayFileSuffix = "database.json";

        private readonly string _logsFolder;
        private readonly string _settingsFile;
        private readonly TimeProvider _time;

        // Two writers on the same file would fail or mix their content.
        private readonly SemaphoreSlim _writeLock = new(1, 1);

        public JsonDatabase() : this(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinTracker"),
            TimeProvider.System)
        {
        }

        public JsonDatabase(string rootFolder, TimeProvider time)
        {
            _logsFolder = Path.Combine(rootFolder, "logs");
            _settingsFile = Path.Combine(rootFolder, "settings", "settings.json");
            _time = time;
        }

        public Task SaveAsync(DateOnly day, IEnumerable<ApplicationInfo> applications)
        {
            // Serialized before the first await: the caller can change its list while the file is written.
            string json = JsonSerializer.Serialize(ApplicationInfo.ToDtoList(applications));
            return WriteAsync(DayFile(day), json);
        }

        public Task SaveAsync(UserSettings userSettings)
            => WriteAsync(_settingsFile, JsonSerializer.Serialize(userSettings));

        public Task<List<ApplicationInfo>> LoadAsync(DateOnly day) => LoadFileAsync(DayFile(day));

        public async Task<UserSettings?> LoadUserSettingsAsync()
            => await ReadAsync<UserSettings>(_settingsFile).ConfigureAwait(false);

        public async Task<List<ApplicationInfo>> LoadManyAsync(DateOnly from, DateOnly to)
        {
            List<ApplicationInfo> total = [];
            try
            {
                foreach (string file in DayFiles())
                {
                    if (!file.EndsWith(DayFileSuffix, StringComparison.OrdinalIgnoreCase)) continue;
                    if (DayOf(file) is not { } day || day < from || day > to) continue;

                    foreach (ApplicationInfo application in await LoadFileAsync(file).ConfigureAwait(false))
                    {
                        ApplicationInfo? known = total.FirstOrDefault(d => d.Match(application));
                        if (known is null) total.Add(application);
                        else known.AddTime(application.TimeElapsed);
                    }
                }
                return total;
            }
            catch (Exception ex)
            {
                throw new GetManyFilesException(ex.Message, ex);
            }
        }

        public void DeleteOldFile(int olderThan = 30)
        {
            DateOnly oldest = DateOnly.FromDateTime(_time.GetLocalNow().DateTime).AddDays(-olderThan);
            foreach (string file in DayFiles())
            {
                if (DayOf(file) is not { } day || day >= oldest) continue;
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Debug.WriteLine($"[ERR] {file} was not deleted, {ex.Message}");
                }
            }
        }

        private string DayFile(DateOnly day)
            => Path.Combine(_logsFolder, day.ToString(DayFormat, CultureInfo.InvariantCulture) + DayFileSuffix);

        private string[] DayFiles() => Directory.Exists(_logsFolder) ? Directory.GetFiles(_logsFolder) : [];

        /// <summary>The day is in the file name: the creation date changes when a file is copied or restored.</summary>
        private static DateOnly? DayOf(string file)
        {
            string name = Path.GetFileName(file);
            return name.Length > DayFormat.Length
                && DateOnly.TryParseExact(name[..DayFormat.Length], DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day)
                ? day : null;
        }

        private static async Task<List<ApplicationInfo>> LoadFileAsync(string file)
        {
            List<ApplicationInfoDto>? dtos = await ReadAsync<List<ApplicationInfoDto>>(file).ConfigureAwait(false);
            return dtos is null ? [] : ApplicationInfoDto.ToInfoList(dtos);
        }

        private static async Task<T?> ReadAsync<T>(string file) where T : class
        {
            if (!File.Exists(file)) return null;
            try
            {
                return JsonSerializer.Deserialize<T>(await File.ReadAllTextAsync(file).ConfigureAwait(false));
            }
            catch (JsonException ex)
            {
                // Keep the unreadable file: the next save would replace it.
                Debug.WriteLine($"[ERR] {file} is not readable, {ex.Message}");
                File.Move(file, file + ".corrupt", overwrite: true);
                return null;
            }
        }

        /// <summary>Write next to the file, then replace it: a crash during the write keeps the previous version.</summary>
        private async Task WriteAsync(string file, string json)
        {
            await _writeLock.WaitAsync().ConfigureAwait(false);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                string temporary = file + ".tmp";
                await File.WriteAllTextAsync(temporary, json).ConfigureAwait(false);
                File.Move(temporary, file, overwrite: true);
            }
            finally
            {
                _writeLock.Release();
            }
        }
    }
}
