using PdfAnalysisTokenEstimator.Application;
using PdfAnalysisTokenEstimator.ConsoleHost;
using AiConnector = PdfAnalysisTokenEstimator.AzureOpenAiConnector.AzureOpenAiConnector;
using App = PdfAnalysisTokenEstimator.Application.Application;
using PdfReader = PdfAnalysisTokenEstimator.PdfFileReader.PdfFileReader;

Log4NetApplicationLog? log = null;
var apiKey = Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY") ?? "";
var cancellation = new ConsoleCancellationHandler();

try
{
    var commandLine = CommandLine.Parse(args);
    if (commandLine.ShowHelp)
    {
        Console.WriteLine(CommandLine.Help);
        return 0;
    }

    var settings = AppSettings.Load(commandLine.ConfigPath);
    apiKey = settings.AzureOpenAi.ApiKey;
    var azureOptions = settings.CreateAzureOptions();
    log = new Log4NetApplicationLog(settings.Log4Net, apiKey);
    log.Info($"Starting managed PDF extraction PoC. Image detail={settings.AzureOpenAi.ImageDetail}; " +
        $"max output tokens={settings.AzureOpenAi.MaxOutputTokens}. No automatic HTTP retries.");

    using var handler = new HttpClientHandler();
    handler.AllowAutoRedirect = false;
    using var httpClient = new HttpClient(handler);
    httpClient.Timeout = Timeout.InfiniteTimeSpan;
    var ai = new AiConnector(httpClient, azureOptions);
    var app = new App(ai, new PdfReader(), log);
    return await app.RunAsync(commandLine.PdfPath!, settings.Prompt, cancellation.Token);
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    ReportError("Cancelled. An in-flight Azure request may have consumed unreported tokens.");
    return 130;
}
catch (ProcessingException exception)
{
    ReportError(exception.Message);
    return 1;
}
catch (Exception exception)
{
    ReportError($"Unexpected failure ({exception.GetType().Name}). Check configuration, file permissions, and the preceding progress entries.");
    return 1;
}
finally
{
    cancellation.Dispose();
    log?.Dispose();
}

void ReportError(string message)
{
    var safeMessage = string.IsNullOrEmpty(apiKey) ? message : message.Replace(apiKey, "[REDACTED]", StringComparison.Ordinal);
    if (log is not null)
    {
        try
        {
            log.Error(safeMessage);
            return;
        }
        catch (ProcessingException)
        {
        }
    }
    Console.Error.WriteLine($"ERROR: {safeMessage}");
}
