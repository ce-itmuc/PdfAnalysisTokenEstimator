using log4net;
using log4net.Appender;
using log4net.Config;
using log4net.Layout;
using log4net.Repository.Hierarchy;
using PdfAnalysisTokenEstimator.Application;

namespace PdfAnalysisTokenEstimator.ConsoleHost;

public sealed class Log4NetApplicationLog : IApplicationLog, IDisposable
{
    private readonly Hierarchy _repository;
    private readonly ILog _logger;
    private readonly BoundedFileAppender _fileAppender;
    private readonly string _apiKey;

    public Log4NetApplicationLog(Log4NetSettings settings, string apiKey)
    {
        settings.Validate();
        _apiKey = apiKey;
        try
        {
            _fileAppender = new BoundedFileAppender(settings.File.Path, settings.File.MaximumSizeBytes);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new ProcessingException("Cannot open the log file. Check Log4Net.File.Path, directory permissions, and whether another instance is using it.");
        }

        var fileLayout = new PatternLayout(settings.File.Pattern);
        fileLayout.ActivateOptions();
        _fileAppender.Layout = fileLayout;
        _fileAppender.ActivateOptions();
        var consoleLayout = new PatternLayout(settings.Console.Pattern);
        consoleLayout.ActivateOptions();
        var consoleAppender = new ConsoleAppender
        {
            Layout = consoleLayout,
            Target = settings.Console.Target
        };
        consoleAppender.ActivateOptions();
        _repository = (Hierarchy)LogManager.CreateRepository($"{settings.LoggerName}-{Guid.NewGuid():N}");
        BasicConfigurator.Configure(_repository, consoleAppender, _fileAppender);
        _repository.Root.Level = settings.GetLevel();
        _logger = LogManager.GetLogger(_repository.Name, settings.LoggerName);
    }

    public void Info(string message)
    {
        _logger.Info(Redact(message));
        CheckFile();
    }

    public void Warn(string message)
    {
        _logger.Warn(Redact(message));
        CheckFile();
    }

    public void Error(string message)
    {
        _logger.Error(Redact(message));
        CheckFile();
    }

    public void Dispose() => _repository.Shutdown();

    private string Redact(string message) => string.IsNullOrEmpty(_apiKey)
        ? message
        : message.Replace(_apiKey, "[REDACTED]", StringComparison.Ordinal);

    private void CheckFile()
    {
        if (_fileAppender.HasFailed)
        {
            throw new ProcessingException("Writing the log file failed; processing stopped. Check disk space and file access.");
        }
    }
}
