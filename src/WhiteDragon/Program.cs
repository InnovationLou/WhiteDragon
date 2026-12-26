using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading;

namespace WhiteDragon;

internal static class Program
{
#if PERSONAL
    public const string Title = "ChatGPT 白龙娘";
#else
    public const string Title = "白龙娘 WhiteDragon";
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
                signal.Set();
                return;
            }
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WhiteDragon");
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
