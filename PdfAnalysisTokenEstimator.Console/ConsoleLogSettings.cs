using PdfAnalysisTokenEstimator.Application;

namespace PdfAnalysisTokenEstimator.ConsoleHost;

public sealed class ConsoleLogSettings
{
    public string Target { get; set; } = "Console.Out";
    public string Pattern { get; set; } = "%date{ISO8601} %-5level %message%newline";

    public void Validate()
    {
        if (Target is not ("Console.Out" or "Console.Error"))
        {
            throw new ProcessingException("Log4Net.Console.Target must be Console.Out or Console.Error.");
        }

        if (string.IsNullOrWhiteSpace(Pattern))
        {
            throw new ProcessingException("Log4Net.Console.Pattern must not be empty.");
        }
    }
}
