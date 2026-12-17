using WinTracker.Models;

namespace WinTracker.Services
{
    public interface ITrackingService
    {
        /// <summary>The applications of the current day, loaded once from the database and then kept up to date.</summary>
        Task<ApplicationInfos> LoadAsync();

        /// <summary>
        /// Track the foreground application until cancellation. Call it from the UI thread:
        /// the observable list is changed on the caller's synchronization context.
        /// </summary>
        Task RunAsync(CancellationToken cancellationToken = default);

        /// <summary>Write the current day now.</summary>
        Task SaveAsync();
    }
}
