using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading;

namespace WhiteDragon;

internal static class Program
{
    public const string Title = "白龙娘 WhiteDragon";
#if STORE_BUILD
    const string StoreMarker = @"Local\WhiteDragon_Store_3b03e9e0";
#endif
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool settings = args.Contains("--settings", StringComparer.OrdinalIgnoreCase);
        try
        {
            // Opening a second copy recovers a hidden or click-through pet.
            using var signal = new EventWaitHandle(false, EventResetMode.AutoReset,
                @"Local\WhiteDragon_Studio_3b03e9e0", out bool first);
            if (!first)
            {
#if STORE_BUILD
                // Don't open the standalone edition's settings as if they
                // belonged to this package. Its data and login task are separate.
                if (!EventWaitHandle.TryOpenExisting(StoreMarker, out var marker))
                {
                    MessageBox.Show("安装版或便携版白龙娘正在运行。请先从系统托盘退出桌宠，再打开商店版。两个版本的角色和设置独立保存。",
                        Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                marker.Dispose();
#endif
                signal.Set();
                return;
            }
#if STORE_BUILD
            using var storeMarker = new EventWaitHandle(false, EventResetMode.ManualReset, StoreMarker);
            var folder = Path.Combine(Windows.Storage.ApplicationData.Current.LocalFolder.Path, "WhiteDragon");
#else
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WhiteDragon");
#endif
            using var pet = new DesktopPet(signal, folder);
            if (settings)
                pet.Shown += (_, _) => pet.BeginInvoke(new Action(pet.OpenStudio));
            Application.Run(pet);
        }
        catch (Exception e)
        {
            MessageBox.Show("无法启动桌宠。\n" + e.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
