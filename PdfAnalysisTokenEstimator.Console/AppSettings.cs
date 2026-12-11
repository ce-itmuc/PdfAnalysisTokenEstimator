using System.Text.Json;
using System.Text.Json.Serialization;
using PdfAnalysisTokenEstimator.Application;
using PdfAnalysisTokenEstimator.AzureOpenAiConnector;

namespace PdfAnalysisTokenEstimator.ConsoleHost;

public sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public AzureSettings AzureOpenAi { get; set; } = new();
    public string Prompt { get; set; } = "";
    public Log4NetSettings Log4Net { get; set; } = new();

    public static AppSettings Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var settings = JsonSerializer.Deserialize<AppSettings>(stream, JsonOptions)
                ?? throw new ProcessingException("Configuration must contain a JSON object.");
            if (settings.AzureOpenAi is null || string.IsNullOrWhiteSpace(settings.Prompt) || settings.Log4Net is null)
            {
                throw new ProcessingException("Configuration requires AzureOpenAi, a non-empty Prompt, and Log4Net settings.");
            }

            settings.Log4Net.Validate();

            settings.AzureOpenAi.Endpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT") ?? settings.AzureOpenAi.Endpoint;
            settings.AzureOpenAi.Deployment = Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME") ?? settings.AzureOpenAi.Deployment;
            settings.AzureOpenAi.ApiKey = Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY") ?? settings.AzureOpenAi.ApiKey;
            return settings;
        }
        catch (JsonException)
        {
            throw new ProcessingException("Configuration is invalid JSON or contains unknown settings. Compare it with the supplied appsettings.json.");
        }
        catch (IOException)
        {
            throw new ProcessingException("Cannot read the configuration file. Use --config to specify its path.");
        }
        catch (UnauthorizedAccessException)
        {
            throw new ProcessingException("Cannot read the configuration file: access denied.");
        }
    }

    public AzureOpenAiOptions CreateAzureOptions()
    {
        var apiKey = AzureOpenAi.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Any(char.IsControl))
        {
            throw new ProcessingException("Set a valid AzureOpenAi.ApiKey in configuration or the AZURE_OPENAI_API_KEY environment variable.");
        }

        if (!Uri.TryCreate(AzureOpenAi.Endpoint, UriKind.Absolute, out var endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttps || endpoint.AbsolutePath != "/" ||
            endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0 || endpoint.UserInfo.Length != 0)
        {
            throw new ProcessingException("AzureOpenAi.Endpoint must be an HTTPS resource-root URL, for example https://RESOURCE.openai.azure.com/ (no API path or query).");
        }

        if (string.IsNullOrWhiteSpace(AzureOpenAi.Deployment))
        {
            throw new ProcessingException("Set AzureOpenAi.Deployment or AZURE_OPENAI_DEPLOYMENT_NAME to your Azure deployment name.");
        }

        if (AzureOpenAi.MaxOutputTokens <= 0 || AzureOpenAi.TimeoutSeconds <= 0 || AzureOpenAi.TimeoutSeconds > 3600 || AzureOpenAi.MaxImagesPerPage <= 0)
        {
            throw new ProcessingException("MaxOutputTokens and MaxImagesPerPage must be positive; TimeoutSeconds must be 1..3600.");
        }

        if (AzureOpenAi.ImageDetail is not ("auto" or "low" or "high"))
        {
            throw new ProcessingException("ImageDetail must be auto, low, or high.");
        }

        return new AzureOpenAiOptions
        {
            Endpoint = endpoint,
            ApiKey = apiKey,
            Deployment = AzureOpenAi.Deployment,
            MaxOutputTokens = AzureOpenAi.MaxOutputTokens,
            ImageDetail = AzureOpenAi.ImageDetail,
            MaxImagesPerPage = AzureOpenAi.MaxImagesPerPage,
            Timeout = TimeSpan.FromSeconds(AzureOpenAi.TimeoutSeconds)
        };
    }
}
