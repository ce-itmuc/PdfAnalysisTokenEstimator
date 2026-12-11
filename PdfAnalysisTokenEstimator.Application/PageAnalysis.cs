namespace PdfAnalysisTokenEstimator.Application;

public sealed record PageAnalysis(string Response, string FinishReason, TokenUsage Usage)
{
    public bool IsSuccessful => FinishReason == "stop" && !string.IsNullOrWhiteSpace(Response);
}
