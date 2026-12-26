using Microsoft.Win32.SafeHandles;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace WhiteDragon;

// Wait off the UI thread, then post one frame. Re-arm only after painting so a
// slow frame or a blocked window never leaves a backlog of animation messages.
internal sealed class FrameClock(Control window, Action tick) : IDisposable
{
    sealed class Alarm : WaitHandle
    {
        const uint HighResolution = 2, SynchronizeAndModify = 0x100002;

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes, IntPtr name, uint flags, uint access);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetWaitableTimer(SafeWaitHandle handle, ref long due, int period, IntPtr callback, IntPtr arg, bool resume);

        public Alarm()
        {
            var handle = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, HighResolution, SynchronizeAndModify);
            if (handle.IsInvalid)
            {
                handle.Dispose();
                handle = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, 0, SynchronizeAndModify);
            }
            if (handle.IsInvalid)
                throw new Win32Exception();
            SafeWaitHandle = handle;
        }

        internal void Arm(double seconds)
        {
            long due = -(long)Math.Max(1, seconds * TimeSpan.TicksPerSecond);
            if (!SetWaitableTimer(SafeWaitHandle, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                throw new Win32Exception();
        }
    }

    readonly Alarm alarm = new();
    readonly Stopwatch clock = new();
    RegisteredWaitHandle? registration;
    volatile bool stopped;
    double deadline;
    internal double Period { get; set; } = 1.0 / 60;

    internal static double Rate(int cap, bool interactive, double idleAnimationFps) =>
        interactive ? cap : Math.Min(cap, Math.Max(24, idleAnimationFps));

    internal void Start()
    {
        registration = ThreadPool.RegisterWaitForSingleObject(alarm, OnSignal, null, Timeout.Infinite, false);
        clock.Start();
        Render();
    }

    void OnSignal(object? state, bool timedOut)
    {
        if (stopped)
            return;
        try
        {
            window.BeginInvoke((Action)Render);
        }
        catch (InvalidOperationException) when (stopped) { }
    }

    internal static double NextDeadline(double target, double start, double end, double period)
    {
        // Absorb small scheduling jitter. Drop missed frames after a stall.
        if (start - target > period * .5)
            target = start;
        return Math.Max(target + period, end + .0005);
    }

    void Render()
    {
        if (stopped)
            return;
        double start = clock.Elapsed.TotalSeconds;
        tick();
        if (stopped)
            return;
        double end = clock.Elapsed.TotalSeconds;
        deadline = NextDeadline(deadline, start, end, Period);
        alarm.Arm(deadline - end);
    }

    internal void Stop()
    {
        stopped = true;
        registration?.Unregister(null);
        registration = null;
    }

    public void Dispose()
    {
        Stop();
        alarm.Dispose();
    }
}
