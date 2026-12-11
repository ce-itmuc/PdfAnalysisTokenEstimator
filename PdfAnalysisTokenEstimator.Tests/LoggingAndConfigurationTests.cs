using System.Text;
using System.Text.Json;
using log4net.Core;
using log4net.Layout;
using PdfAnalysisTokenEstimator.Application;
using PdfAnalysisTokenEstimator.ConsoleHost;
using Xunit;

namespace PdfAnalysisTokenEstimator.Tests;

[Collection(nameof(ConsoleLoggingCollection))]
public sealed class LoggingAndConfigurationTests
{
    [Theory]
    [InlineData(BoundedFileAppender.MaximumBytes)]
    [InlineData(1024)]
    public void FileCapAppliesToRolloverAndOversizedUnicodeEventsWithoutBackups(int maximumBytes)
    {
        var path = Path.Combine(Path.GetTempPath(), $"poc-log-{Guid.NewGuid():N}.log");
        try
        {
            var appender = new BoundedFileAppender(path, maximumBytes) { Layout = new PatternLayout("%message%newline") };
            appender.ActivateOptions();
            try
            {
                Write(appender, new string('a', maximumBytes * 3 / 5));
                Write(appender, new string('b', maximumBytes * 3 / 5));
                Assert.True(new FileInfo(path).Length <= maximumBytes);
                Assert.StartsWith("b", Encoding.UTF8.GetString(ReadActiveLog(path)));

                Write(appender, string.Concat(Enumerable.Repeat("🙂", maximumBytes / 3)));
                var bytes = ReadActiveLog(path);
                Assert.True(bytes.Length <= maximumBytes);
                var text = new UTF8Encoding(false, true).GetString(bytes);
                Assert.Contains("Log event truncated", text);
                Assert.False(appender.HasFailed);

                Write(appender, "FINAL total=123");
                Assert.Contains("FINAL total=123", Encoding.UTF8.GetString(ReadActiveLog(path)));
                Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + "*"));
            }
            finally { appender.Close(); }
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ApiKeyIsRedactedFromResponses()
    {
        var path = Path.Combine(Path.GetTempPath(), $"poc-log-{Guid.NewGuid():N}.log");
        try
        {
            var settings = new Log4NetSettings { File = new FileLogSettings { Path = path } };
            using (var log = new Log4NetApplicationLog(settings, "secret-for-test"))
            {
                log.Info("AI response accidentally contains secret-for-test");
            }

            var text = File.ReadAllText(path);
            Assert.DoesNotContain("secret-for-test", text);
            Assert.Contains("[REDACTED]", text);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void JsonLoggingSettingsControlBothOutputsAndPreserveRedaction()
    {
        var configPath = Path.Combine(Path.GetTempPath(), $"poc-config-{Guid.NewGuid():N}.json");
        var logPath = Path.Combine(Path.GetTempPath(), $"poc-log-{Guid.NewGuid():N}.log");
        var originalError = Console.Error;
        using var consoleOutput = new StringWriter();
        try
        {
            var logging = new Log4NetSettings
            {
                Level = "warn",
                LoggerName = "CustomLogger",
                Console = new ConsoleLogSettings
                {
                    Target = "Console.Error",
                    Pattern = "CONSOLE|%logger|%level|%message%newline"
                },
                File = new FileLogSettings
                {
                    Path = logPath,
                    Pattern = "FILE|%logger|%level|%message%newline",
                    MaximumSizeBytes = 2048
                }
            };
            File.WriteAllText(configPath, JsonSerializer.Serialize(new
            {
                Prompt = "Summarize",
                Log4Net = logging
            }));
            var settings = AppSettings.Load(configPath);
            Console.SetError(consoleOutput);
            using (var log = new Log4NetApplicationLog(settings.Log4Net, "test-secret"))
            {
                log.Info("filtered message");
                log.Warn("visible test-secret");
            }

            Assert.Equal($"FILE|CustomLogger|WARN|visible [REDACTED]{Environment.NewLine}", File.ReadAllText(logPath));
            Assert.Equal($"CONSOLE|CustomLogger|WARN|visible [REDACTED]{Environment.NewLine}", consoleOutput.ToString());
            Assert.Equal(2048, settings.Log4Net.File.MaximumSizeBytes);
        }
        finally
        {
            Console.SetError(originalError);
            File.Delete(configPath);
            File.Delete(logPath);
        }
    }

    [Theory]
    [InlineData("""{"Level":"INVALID"}""")]
    [InlineData("""{"Level":null}""")]
    [InlineData("""{"LoggerName":""}""")]
    [InlineData("""{"Console":null}""")]
    [InlineData("""{"Console":{"Target":"invalid"}}""")]
    [InlineData("""{"Console":{"Pattern":""}}""")]
    [InlineData("""{"File":null}""")]
    [InlineData("""{"File":{"Path":""}}""")]
    [InlineData("""{"File":{"Pattern":null}}""")]
    [InlineData("""{"File":{"MaximumSizeBytes":1023}}""")]
    [InlineData("""{"File":{"MaximumSizeBytes":10485761}}""")]
    [InlineData("""{"File":{"UnknownSetting":true}}""")]
    [InlineData("null")]
    public void InvalidLoggingConfigurationIsRejectedDuringLoading(string loggingJson)
    {
        var path = Path.Combine(Path.GetTempPath(), $"poc-config-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, $$"""{"Prompt":"Summarize","Log4Net":{{loggingJson}}}""");
            Assert.Throws<ProcessingException>(() => AppSettings.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("http://example.openai.azure.com/")]
    [InlineData("https://example.openai.azure.com/openai/v1/")]
    [InlineData("https://user:password@example.openai.azure.com/")]
    [InlineData("https://example.openai.azure.com/?api-key=secret")]
    public void ConfigurationRejectsNonRootOrUnsafeEndpoints(string endpoint)
    {
        var settings = new AppSettings { AzureOpenAi = new AzureSettings { Endpoint = endpoint, Deployment = "model", ApiKey = "secret" } };
        Assert.Throws<ProcessingException>(settings.CreateAzureOptions);
    }

    [Fact]
    public void CommandLineAcceptsQuotedPathsAndRejectsExtras()
    {
        var args = CommandLine.Parse(["a document.pdf", "--config", "custom settings.json"]);
        Assert.EndsWith("a document.pdf", args.PdfPath);
        Assert.EndsWith("custom settings.json", args.ConfigPath);
        Assert.Throws<ProcessingException>(() => CommandLine.Parse(["one.pdf", "two.pdf"]));
        Assert.True(CommandLine.Parse(["--help"]).ShowHelp);
    }

    private static byte[] ReadActiveLog(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static void Write(BoundedFileAppender appender, string message) =>
        appender.DoAppend(new LoggingEvent(new LoggingEventData { Level = Level.Info, Message = message }));
}
