using WinTracker.Models;

namespace WinTracker.Services
{
    /// <summary>The application in front of the user.</summary>
    public record ForegroundApplication(ProcessInfo Process, string? FileName);

    public interface IForegroundApplicationProvider
    {
        /// <summary>Returns null when there is none, or when Windows refuses access to it.</summary>
        ForegroundApplication? GetCurrent();
    }
}
