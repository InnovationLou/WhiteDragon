using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
#if !STORE_BUILD
using Microsoft.Win32;
#endif

namespace WhiteDragon;

internal static class DesktopServices
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out NativeRect r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Point point);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint id);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint flags, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder name, int max);
    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }
    public static bool Fullscreen(Point location)
    {
        var handle = GetForegroundWindow();
        if (handle == IntPtr.Zero || handle == GetDesktopWindow() || handle == GetShellWindow())
            return false;
        GetWindowThreadProcessId(handle, out uint pid);
        if (pid == Environment.ProcessId)
            return false;
        var name = new System.Text.StringBuilder(96);
        GetClassName(handle, name, name.Capacity);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
            return false;
        var origin = Point.Empty;
        if (!GetClientRect(handle, out var r) || !ClientToScreen(handle, ref origin))
            return false;
        var b = Screen.FromPoint(location).Bounds;
        return origin.X <= b.Left && origin.X + r.Right >= b.Right && origin.Y <= b.Top && origin.Y + r.Bottom >= b.Bottom;
    }
    public static bool BindKeys(IntPtr hwnd, bool enabled)
    {
        var keys = new[] { Keys.H, Keys.P, Keys.S };
        for (int i = 0; i < keys.Length; i++)
            UnregisterHotKey(hwnd, 100 + i);
        if (!enabled)
            return true;
        for (int i = 0; i < keys.Length; i++)
        {
            if (RegisterHotKey(hwnd, 100 + i, 0x4003, (uint)keys[i]))
                continue;
            for (int j = 0; j < i; j++)
                UnregisterHotKey(hwnd, 100 + j);
            return false;
        }
        return true;
    }
#if STORE_BUILD
    public static bool Startup
    {
        get => StoreStartup.Enabled;
        set => StoreStartup.Enabled = value;
    }
#else
    const string RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "WhiteDragon";
    static string Command => "\"" + Environment.ProcessPath + "\"";
    public static bool Startup
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
                return string.Equals(key?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase);
            }
            catch (UnauthorizedAccessException) { return false; }
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegistryPath, true);
            if (value)
                key.SetValue(ValueName, Command, RegistryValueKind.String);
            else if (Startup)
                key.DeleteValue(ValueName, false);
        }
    }
#endif
}
