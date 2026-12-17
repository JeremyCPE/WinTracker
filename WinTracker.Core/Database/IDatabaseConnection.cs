using WinTracker.Models;

namespace WinTracker.Database
{
    public interface IDatabaseConnection
    {
        /// <summary>Delete the files of the days that are more than <paramref name="olderThan"/> days old.</summary>
        void DeleteOldFile(int olderThan = 30);

        /// <summary>Load one day. Returns an empty list when nothing was recorded.</summary>
        Task<List<ApplicationInfo>> LoadAsync(DateOnly day);

        /// <summary>Load the days from <paramref name="from"/> to <paramref name="to"/> included, one total per application.</summary>
        Task<List<ApplicationInfo>> LoadManyAsync(DateOnly from, DateOnly to);

        /// <summary>Replace the file of the day.</summary>
        Task SaveAsync(DateOnly day, IEnumerable<ApplicationInfo> applications);

        Task<UserSettings?> LoadUserSettingsAsync();

        Task SaveAsync(UserSettings userSettings);
    }
}
