using MainClient.Models;
using System.Diagnostics;
namespace MainClient.Scheduler
{
    public sealed record ClientRuntime(
          string ClientId,
          string ExecutablePath,
          Process Process,
          ConsumerModel Consumer,
          DateTime StartedUtc);
}
