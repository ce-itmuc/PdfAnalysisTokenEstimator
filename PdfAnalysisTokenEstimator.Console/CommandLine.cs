using PdfAnalysisTokenEstimator.Application;

namespace PdfAnalysisTokenEstimator.ConsoleHost;

public sealed record CommandLine(string? PdfPath, string ConfigPath, bool ShowHelp)
{
    public const string Help = """
        PDF analysis token measurement (managed .NET 10)

        Usage:
          dotnet run --project PdfAnalysisTokenEstimator.Console/PdfAnalysisTokenEstimator.Console.csproj -- "document.pdf" [--config "settings.json"]

        Configuration defaults to appsettings.json beside the executable.
        Set AzureOpenAi.ApiKey in appsettings.json or use the AZURE_OPENAI_API_KEY environment variable.
        AZURE_OPENAI_ENDPOINT, AZURE_OPENAI_DEPLOYMENT_NAME, and AZURE_OPENAI_API_KEY override settings.
        The deployment must support Azure OpenAI v1 chat completions and image inputs for scanned PDFs.
        Log4Net.File.Path is relative to the current working directory unless absolute.

        Exit codes: 0=completed, 1=failed, 2=completed with omissions/missing usage, 130=cancelled.
        """;

    public static CommandLine Parse(string[] args)
    {
        if (args is ["--help" or "-h"])
        {
            return new CommandLine(null, "", true);
        }

        string? pdfPath = null;
        string? configPath = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--config" && configPath is null && i + 1 < args.Length)
            {
                configPath = Path.GetFullPath(args[++i]);
            }
            else if (!args[i].StartsWith('-') && pdfPath is null)
            {
                pdfPath = Path.GetFullPath(args[i]);
            }
            else
            {
                throw new ProcessingException("Invalid command-line arguments. Use --help for usage.");
            }
        }
        return pdfPath is null
            ? throw new ProcessingException("Supply a PDF file path. Use --help for usage.")
            : new CommandLine(pdfPath, configPath ?? Path.Combine(AppContext.BaseDirectory, "appsettings.json"), false);
    }
}
