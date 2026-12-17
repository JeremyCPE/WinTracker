using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WinTracker.Utils
{
    /// <summary>Icon of an executable, read once per path. No icon when the program is no longer installed.</summary>
    public class FileNameToIconConverter : IValueConverter
    {
        private readonly Dictionary<string, ImageSource?> _icons = [];

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not string fileName) return null;
            if (!_icons.TryGetValue(fileName, out ImageSource? icon))
            {
                _icons[fileName] = icon = Extract(fileName);
            }
            return icon;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();

        private static ImageSource? Extract(string fileName)
        {
            try
            {
                using Icon? icon = Icon.ExtractAssociatedIcon(fileName);
                if (icon is null) return null;
                BitmapSource image = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ERR] No icon for {fileName}, {ex.Message}");
                return null;
            }
        }
    }
}
