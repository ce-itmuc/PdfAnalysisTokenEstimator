using PdfAnalysisTokenEstimator.Application;

namespace PdfAnalysisTokenEstimator.Tests;

internal sealed class FakeAi(List<string> events, PageAnalysis result) : IAiConnector
{
    public bool FailProbe
    {
        get; init;
    }

    public Task<TokenUsage> VerifyConnectivityAsync(CancellationToken cancellationToken)
    {
        events.Add("probe");
        return FailProbe
            ? throw new ProcessingException("probe failed")
            : Task.FromResult(new TokenUsage(1000, 100, 1100));
    }

    public Task<PageAnalysis> AnalyzeAsync(PdfPage page, string prompt, Action onSubmitted,
        CancellationToken cancellationToken)
    {
        events.Add($"send{page.Number}");
        onSubmitted();
        return Task.FromResult(result);
    }
}
