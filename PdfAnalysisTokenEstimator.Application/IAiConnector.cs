namespace PdfAnalysisTokenEstimator.Application;

public interface IAiConnector
{
    Task<TokenUsage> VerifyConnectivityAsync(CancellationToken cancellationToken);

    Task<PageAnalysis> AnalyzeAsync(PdfPage page, string prompt, Action onSubmitted,
        CancellationToken cancellationToken);
}
