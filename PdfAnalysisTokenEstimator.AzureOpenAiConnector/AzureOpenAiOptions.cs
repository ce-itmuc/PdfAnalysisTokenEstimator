namespace PdfAnalysisTokenEstimator.AzureOpenAiConnector;

public sealed class AzureOpenAiOptions
{
    public required Uri Endpoint
    {
        get; init;
    }
    public required string ApiKey
    {
        get; init;
    }
    public required string Deployment
    {
        get; init;
    }
    public int MaxOutputTokens { get; init; } = 1024;
    public string ImageDetail { get; init; } = "high";
    public int MaxImagesPerPage { get; init; } = 10;
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(120);
}
