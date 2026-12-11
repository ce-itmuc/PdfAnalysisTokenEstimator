using PdfAnalysisTokenEstimator.Application;
using LogLevel = log4net.Core.Level;

namespace PdfAnalysisTokenEstimator.ConsoleHost;

public sealed class Log4NetSettings
{
    public string Level { get; set; } = "INFO";
    public string LoggerName { get; set; } = "PdfAnalysis";
    public ConsoleLogSettings Console { get; set; } = new();
    public FileLogSettings File { get; set; } = new();

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(LoggerName) || Console is null || File is null)
        {
            throw new ProcessingException("Log4Net requires a non-empty LoggerName, Console, and File settings.");
        }

        _ = GetLevel();
        Console.Validate();
        File.Validate();
    }

    public LogLevel GetLevel()
    {
        if (string.IsNullOrWhiteSpace(Level))
        {
            throw new ProcessingException("Log4Net.Level must not be empty.");
        }

        return Level.ToUpperInvariant() switch
        {
            "ALL" => LogLevel.All,
            "DEBUG" => LogLevel.Debug,
            "INFO" => LogLevel.Info,
            "WARN" => LogLevel.Warn,
            "ERROR" => LogLevel.Error,
            "FATAL" => LogLevel.Fatal,
            "OFF" => LogLevel.Off,
            _ => throw new ProcessingException("Log4Net.Level must be ALL, DEBUG, INFO, WARN, ERROR, FATAL, or OFF.")
        };
    }
}
