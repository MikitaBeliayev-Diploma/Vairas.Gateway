namespace Vairas.Gateway.Tests.Infrastructure;

/// <summary>Collects every message the Gateway host logs, so a test can read what reached the log.</summary>
public sealed class CaptureLogs : ILoggerProvider
{
    public ConcurrentQueue<string> Messages { get; } = new();

    public ILogger CreateLogger(string categoryName)
    {
        return new CaptureLogger(Messages);
    }

    public void Dispose() { }
}
