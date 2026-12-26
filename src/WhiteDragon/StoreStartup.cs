#if STORE_BUILD
using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel;

namespace WhiteDragon;

internal static class StoreStartup
{
    const string TaskId = "WhiteDragonStartup";

    public static bool Enabled
    {
        get
        {
            // Failure to read an optional system setting must not block startup.
            try
            {
                return Access(null);
            }
            catch (InvalidOperationException) { return false; }
        }
        set => Access(value);
    }

    // The shared options host is synchronous. Run both WinRT operations on
    // an MTA thread, without depending on the UI context for continuations.
    // Packaged desktop apps don't display a consent dialog for this API.
    static bool Access(bool? requested)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        var token = timeout.Token;
        try
        {
            return Task.Run(() => AccessAsync(requested, token), token)
                .WaitAsync(token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException ex)
        {
            throw new InvalidOperationException("读取登录启动状态超时。请在 Windows 设置的“应用 → 启动”中查看。", ex);
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException("无法访问登录启动任务。请在 Windows 设置的“应用 → 启动”中查看。", ex);
        }
    }

    static async Task<bool> AccessAsync(bool? requested, CancellationToken token)
    {
        var task = await StartupTask.GetAsync(TaskId).AsTask(token);
        var state = task.State;
        var enabled = state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
        if (requested is null || requested == enabled)
            return enabled;

        token.ThrowIfCancellationRequested();
        if (state == StartupTaskState.Enabled)
        {
            task.Disable();
            state = task.State;
        }
        else if (state == StartupTaskState.Disabled)
        {
            state = await task.RequestEnableAsync().AsTask(token);
        }

        enabled = state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
        if (requested != enabled)
        {
            throw new InvalidOperationException(state switch
            {
                StartupTaskState.DisabledByUser => "你已在系统中关闭此项。请在 Windows 设置的“应用 → 启动”中重新开启白龙娘。",
                StartupTaskState.DisabledByPolicy or StartupTaskState.EnabledByPolicy => "系统策略限制了登录启动设置。",
                _ => "未能更改登录启动设置，请稍后重试。"
            });
        }
        return enabled;
    }
}
#endif
