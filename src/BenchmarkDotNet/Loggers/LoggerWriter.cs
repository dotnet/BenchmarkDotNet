namespace BenchmarkDotNet.Loggers;

internal sealed class LoggerWriter(ILogger logger) : StreamOrLoggerWriter
{
    public override ValueTask WriteLineAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.WriteLine();
        return default;
    }

    public override ValueTask WriteLineAsync(string line, LogKind logKind, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.WriteLine(logKind, line);
        return default;
    }

    public override ValueTask WriteAsync(string line, LogKind logKind, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.Write(logKind, line);
        return default;
    }
}
