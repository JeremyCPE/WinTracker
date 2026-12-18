namespace WinTracker.Models
{
    public class UserSettings
    {
        public Theme Theme { get; set; } = Theme.Light;
    }

    public enum Theme
    {
        Light,
        Dark,
    }
}
