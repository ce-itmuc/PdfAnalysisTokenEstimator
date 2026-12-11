using PdfAnalysisTokenEstimator.Application;

namespace PdfAnalysisTokenEstimator.ConsoleHost;

public sealed class FileLogSettings
{
    public string Path { get; set; } = "pdf-analysis.log";
    public string Pattern { get; set; } = "%date{ISO8601} %-5level %message%newline";
    public int MaximumSizeBytes { get; set; } = BoundedFileAppender.MaximumBytes;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Path) || string.IsNullOrWhiteSpace(Pattern))
        {
            throw new ProcessingException("Log4Net.File requires a non-empty Path and Pattern.");
        }

        if (MaximumSizeBytes is < BoundedFileAppender.MinimumBytes or > BoundedFileAppender.MaximumBytes)
        {
            throw new ProcessingException("Log4Net.File.MaximumSizeBytes must be between 1024 and 10485760 (10 MiB).");
        }
    }
}
