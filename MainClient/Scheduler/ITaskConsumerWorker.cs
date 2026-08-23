using Newtonsoft.Json.Linq;

namespace MainClient.Scheduler;

/// <summary>
/// Owns resources that live for the complete lifetime of one dispatch consumer.
/// </summary>
public interface ITaskConsumerWorker : IAsyncDisposable
{
    Task ExecuteAsync(JToken task, CancellationToken cancellationToken);
}
