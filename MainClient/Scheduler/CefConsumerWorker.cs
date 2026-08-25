using Huichuan.Protocol;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MainClient.Scheduler
{
    public sealed class CefConsumerWorker : ITaskConsumerWorker
    {
        private readonly MainForm owner;
        private readonly int consumerId;
        private readonly TimeSpan processLifetime;
        private ClientRuntime? runtime;
        private int completedTasks;
        private int consecutiveFailures;

        public CefConsumerWorker(MainForm owner, int consumerId)
        {
            this.owner = owner;
            this.consumerId = consumerId;
            processLifetime = owner.GetProcessLifetime();
        }

        public async Task ExecuteAsync(JToken task, CancellationToken cancellationToken)
        {
            await EnsureHealthyRuntimeAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await owner.ProcessOneTaskAsync(task, runtime!, consumerId, processLifetime, cancellationToken)
                    .ConfigureAwait(false);
                completedTasks++;
                consecutiveFailures = 0;
            }
            catch (Exception ex)
            {
                consecutiveFailures++;
                if (runtime is not null &&
                    (!MainForm.IsProcessAlive(runtime.Process) ||
                     ex is TimeoutException ||
                     consecutiveFailures >= Math.Max(1, owner._appSettings.CefMaxConsecutiveFailures)))
                {
                    await RecycleAsync("连续失败或进程失效").ConfigureAwait(false);
                }
                throw;
            }

            if (runtime is not null &&
                (MainForm.HasExceededLifetime(runtime, processLifetime) ||
                 completedTasks >= Math.Max(1, owner._appSettings.CefMaxTasksPerProcess) ||
                 HasExceededMemoryLimit(runtime.Process)))
            {
                await RecycleAsync("达到进程轮换条件").ConfigureAwait(false);
            }
        }

        private bool HasExceededMemoryLimit(Process process)
        {
            var limitMb = owner._appSettings.CefMaxMemoryMb;
            if (limitMb <= 0)
                return false;
            try
            {
                process.Refresh();
                return process.WorkingSet64 >= (long)limitMb * 1024 * 1024;
            }
            catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException or System.ComponentModel.Win32Exception)
            {
                return true;
            }
        }

        private async Task EnsureHealthyRuntimeAsync(CancellationToken token)
        {
            if (runtime is not null && MainForm.IsProcessAlive(runtime.Process))
            {
                try
                {
                    var response = await owner.SendCefRequestAsync(
                        runtime,
                        CefProtocol.Messages.Ping,
                        null,
                        TimeSpan.FromSeconds(Math.Max(1, owner._appSettings.CefHealthCheckTimeoutSeconds)),
                        token).ConfigureAwait(false);
                    if (response.Succeeded)
                        return;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    owner.LogWriteLine($"消费者[{consumerId}]健康检查失败：{ex.Message}");
                }
                await RecycleAsync("健康检查失败").ConfigureAwait(false);
            }

            runtime = await owner.EnsureClientRuntimeAsync(null, consumerId, token).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"消费者[{consumerId}]无法启动 CefClient。");
            completedTasks = 0;
            consecutiveFailures = 0;
        }

        private async Task RecycleAsync(string reason)
        {
            if (runtime is null)
                return;
            var oldRuntime = runtime;
            runtime = null;
            await owner.StopClientRuntimeAsync(oldRuntime, reason).ConfigureAwait(false);
            completedTasks = 0;
        }

        public async ValueTask DisposeAsync()
        {
            await RecycleAsync("消费者作用域退出").ConfigureAwait(false);
        }
    }
}
