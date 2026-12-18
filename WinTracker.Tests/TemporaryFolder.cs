namespace WinTracker.Tests;

public sealed class TemporaryFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("wintracker-").FullName;

    public string Logs => System.IO.Path.Combine(Path, "logs");

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
