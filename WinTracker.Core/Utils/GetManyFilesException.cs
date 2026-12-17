namespace WinTracker.Utils
{
    /// <summary>The files of a date range could not be read.</summary>
    public class GetManyFilesException(string message, Exception innerException) : Exception(message, innerException);
}
