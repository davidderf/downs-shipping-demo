namespace Downs.Database.Config;

internal sealed record ConfigStep(string Name, Func<CancellationToken, Task> ExecuteAsync);
