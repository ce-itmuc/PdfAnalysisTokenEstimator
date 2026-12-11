namespace PdfAnalysisTokenEstimator.ConsoleHost;

public sealed class AzureSettings
{
    public string Endpoint { get; set; } = "";
    public string Deployment { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public int MaxOutputTokens { get; set; } = 1024;
    public int TimeoutSeconds { get; set; } = 120;
    public string ImageDetail { get; set; } = "high";
    public int MaxImagesPerPage { get; set; } = 10;
}
