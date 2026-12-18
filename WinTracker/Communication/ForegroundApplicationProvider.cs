using System.Diagnostics;
using WinTracker.Models;
using WinTracker.Services;

namespace WinTracker.Communication
{
    public class ForegroundApplicationProvider : IForegroundApplicationProvider
    {
        public ForegroundApplication? GetCurrent()
        {
            try
            {
                IntPtr window = NativeMethods.GetForegroundWindow();
                if (window == IntPtr.Zero) return null;

                _ = NativeMethods.GetWindowThreadProcessId(window, out uint processId);
                using Process process = Process.GetProcessById((int)processId);
                using ProcessModule? module = process.MainModule;
                if (module is null) return null;

                string? productName = module.FileVersionInfo.ProductName;
                string name = string.IsNullOrWhiteSpace(productName) ? process.ProcessName : productName;
                return new(new ProcessInfo(processId, name), module.FileName);
            }
            catch (Exception ex)
            {
                // The process just ended, or it runs with more rights than WinTracker.
                Debug.WriteLine(ex.Message);
                return null;
            }
        }
    }
}
