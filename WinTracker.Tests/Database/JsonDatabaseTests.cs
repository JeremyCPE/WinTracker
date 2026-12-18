using Microsoft.Extensions.Time.Testing;
using WinTracker.Database;
using WinTracker.Models;
using WinTracker.Utils;
using Xunit;

namespace WinTracker.Tests.Database;

public sealed class JsonDatabaseTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 3, 10);

    private readonly TemporaryFolder _folder = new();
    private readonly JsonDatabase _database;

    public JsonDatabaseTests()
    {
        FakeTimeProvider time = new(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero));
        _database = new JsonDatabase(_folder.Path, time);
    }

    public void Dispose() => _folder.Dispose();

    private static ApplicationInfo App(string name, double seconds, string? path = null)
        => new(new ProcessInfo(1, name), new Category("Browser"), Guid.NewGuid(), Today, TimeSpan.FromSeconds(seconds), path);

    [Fact]
    public async Task A_saved_day_is_loaded_unchanged()
    {
        ApplicationInfo saved = App("Éditeur ☕", 3661.5, @"C:\Tools\editor.exe");
        await _database.SaveAsync(Today, [saved]);

        ApplicationInfo loaded = Assert.Single(await _database.LoadAsync(Today));

        Assert.Equal(saved.Guid, loaded.Guid);
        Assert.Equal("Éditeur ☕", loaded.ProcessInfo.ProcessName);
        Assert.Equal(TimeSpan.FromSeconds(3661.5), loaded.TimeElapsed);
        Assert.Equal(@"C:\Tools\editor.exe", loaded.FileName);
        Assert.Equal("Browser", loaded.Category.Name);
        Assert.Equal(State.Stopped, loaded.State);
    }

    [Fact]
    public async Task A_file_written_by_the_previous_version_is_still_readable()
    {
        Directory.CreateDirectory(_folder.Logs);
        await File.WriteAllTextAsync(Path.Combine(_folder.Logs, "20260310database.json"),
            """[{"Guid":"6f0c2f0e-5a43-4d0c-9d61-0d1c4b1f7a11","DateOnly":"2026-03-10","ProcessInfo":{"ProcessId":42,"ProcessName":"Notepad"},"FileName":"C:\\Windows\\notepad.exe","CategoryDto":{"Name":"Others"},"TimeElapsed":"00:01:05"}]""");

        ApplicationInfo loaded = Assert.Single(await _database.LoadAsync(Today));

        Assert.Equal("Notepad", loaded.ProcessInfo.ProcessName);
        Assert.Equal(TimeSpan.FromSeconds(65), loaded.TimeElapsed);
    }

    [Fact]
    public async Task A_missing_day_is_empty()
    {
        Assert.Empty(await _database.LoadAsync(Today));
        Assert.Empty(await _database.LoadManyAsync(Today, Today));
    }

    [Fact]
    public async Task An_unreadable_file_is_kept_aside()
    {
        Directory.CreateDirectory(_folder.Logs);
        string file = Path.Combine(_folder.Logs, "20260310database.json");
        await File.WriteAllTextAsync(file, "[{\"Guid\":");

        Assert.Empty(await _database.LoadAsync(Today));
        Assert.Equal("[{\"Guid\":", await File.ReadAllTextAsync(file + ".corrupt"));
    }

    [Fact]
    public async Task A_range_adds_the_time_of_each_application_even_after_an_update_moved_it()
    {
        await _database.SaveAsync(Today.AddDays(-1), [App("Chat", 10, @"C:\chat\1.0\chat.exe"), App("Mail", 5)]);
        await _database.SaveAsync(Today, [App("Chat", 20, @"C:\chat\1.1\chat.exe"), App("Music", 7)]);

        List<ApplicationInfo> total = await _database.LoadManyAsync(Today.AddDays(-1), Today);

        Assert.Equal(3, total.Count);
        Assert.Equal(30, total.Single(a => a.ProcessInfo.ProcessName == "Chat").TimeElapsed.TotalSeconds);
        Assert.Equal(5, total.Single(a => a.ProcessInfo.ProcessName == "Mail").TimeElapsed.TotalSeconds);
        Assert.Equal(7, total.Single(a => a.ProcessInfo.ProcessName == "Music").TimeElapsed.TotalSeconds);
    }

    [Fact]
    public async Task A_range_uses_the_day_of_the_file_name_and_includes_both_ends()
    {
        // All these files are created now: their creation date would put them on the same day.
        foreach (int offset in new[] { -3, -2, -1, 0 })
        {
            await _database.SaveAsync(Today.AddDays(offset), [App("Chat", 1)]);
        }

        List<ApplicationInfo> total = await _database.LoadManyAsync(Today.AddDays(-2), Today.AddDays(-1));

        Assert.Equal(2, Assert.Single(total).TimeElapsed.TotalSeconds);
    }

    [Fact]
    public async Task A_range_ignores_other_files()
    {
        await _database.SaveAsync(Today, [App("Chat", 1)]);
        await File.WriteAllTextAsync(Path.Combine(_folder.Logs, "notes.txt"), "hello");
        await File.WriteAllTextAsync(Path.Combine(_folder.Logs, "20260310database.json.tmp"), "[");

        Assert.Single(await _database.LoadManyAsync(Today, Today));
    }

    [Fact]
    public async Task A_locked_file_is_reported_with_one_exception_type()
    {
        await _database.SaveAsync(Today, [App("Chat", 1)]);
        using FileStream locked = new(Path.Combine(_folder.Logs, "20260310database.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await Assert.ThrowsAsync<GetManyFilesException>(() => _database.LoadManyAsync(Today, Today));
    }

    [Fact]
    public async Task Only_files_older_than_the_limit_are_deleted()
    {
        await _database.SaveAsync(Today.AddDays(-31), [App("Chat", 1)]);
        await _database.SaveAsync(Today.AddDays(-30), [App("Chat", 1)]);
        await _database.SaveAsync(Today, [App("Chat", 1)]);
        string notes = Path.Combine(_folder.Logs, "notes.txt");
        await File.WriteAllTextAsync(notes, "hello");
        string corrupt = Path.Combine(_folder.Logs, "20250101database.json.corrupt");
        await File.WriteAllTextAsync(corrupt, "[");

        _database.DeleteOldFile();

        Assert.Empty(await _database.LoadAsync(Today.AddDays(-31)));
        Assert.Single(await _database.LoadAsync(Today.AddDays(-30)));
        Assert.Single(await _database.LoadAsync(Today));
        Assert.True(File.Exists(notes));
        Assert.False(File.Exists(corrupt));
    }

    [Fact]
    public void Deleting_old_files_works_before_the_first_save() => _database.DeleteOldFile();

    [Fact]
    public async Task Simultaneous_saves_leave_a_complete_file()
    {
        await Task.WhenAll(Enumerable.Range(1, 50).Select(i =>
            Task.Run(() => _database.SaveAsync(Today, Enumerable.Range(0, i).Select(n => App($"App {n}", n))))));

        Assert.NotEmpty(await _database.LoadAsync(Today));
        Assert.Single(Directory.GetFiles(_folder.Logs));
    }

    [Fact]
    public async Task Settings_are_saved_and_loaded()
    {
        Assert.Null(await _database.LoadUserSettingsAsync());

        await _database.SaveAsync(new UserSettings { Theme = Theme.Dark });

        Assert.Equal(Theme.Dark, (await _database.LoadUserSettingsAsync())?.Theme);
    }
}
