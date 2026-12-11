namespace PdfAnalysisTokenEstimator.ConsoleHost;

internal sealed class ConsoleCancellationHandler : IDisposable
{
    private readonly CancellationTokenSource _source = new();

    public ConsoleCancellationHandler()
    {
        Console.CancelKeyPress += OnCancelKeyPress;
    }

    public CancellationToken Token => _source.Token;

    public bool IsCancellationRequested => _source.IsCancellationRequested;

    public void Dispose()
    {
        Console.CancelKeyPress -= OnCancelKeyPress;
        _source.Dispose();
    }

    private void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs eventArgs)
    {
        eventArgs.Cancel = true;
        _source.Cancel();
    }
}
