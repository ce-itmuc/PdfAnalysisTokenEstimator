# PdfAnalysisTokenEstimator

PdfAnalysisTokenEstimator is a .NET console application for assessing token usage
when analyzing a PDF document through an Azure OpenAI endpoint. It processes the
document page by page, submitting extracted text, supported embedded images and
page metadata to a configured model deployment. It reports the token usage
returned by Azure OpenAI for each page and accumulates the results.

## Requirements

- **.NET 10 Runtime** for the application's architecture to run the
  framework-dependent executable. The **.NET 10 SDK** is required to build it.
- An accessible Azure OpenAI resource, an API key, and a model deployment
  supporting Azure OpenAI v1 Chat Completions. An image-capable model is needed
  to analyze pages containing images.
- A readable PDF and network access to the Azure endpoint.

PDF extraction uses managed .NET libraries, including PdfPig. No native PDF
renderer or native image codec is required.

## Build and run

Build the solution from the repository root:

```shell
dotnet build PdfAnalysisTokenEstimator.slnx
```

On Windows, run the generated `PdfAnalysisTokenEstimator.Console.exe` from its
build output directory:

```powershell
.\PdfAnalysisTokenEstimator.Console.exe "C:\documents\document.pdf"
```

To specify a different configuration file:

```powershell
.\PdfAnalysisTokenEstimator.Console.exe "C:\documents\document.pdf" --config "C:\config\settings.json"
```

Show command-line help with:

```powershell
.\PdfAnalysisTokenEstimator.Console.exe --help
```

The PDF and configuration paths can be absolute or relative to the current
working directory. Without `--config`, the application reads `appsettings.json`
from the executable's directory. The project copies its
`PdfAnalysisTokenEstimator.Console/appsettings.json` there during build and
publish.

## Azure configuration

In `appsettings.json`, replace the existing values
`https://your-azure-endpoint` and `your-deployed-model` with your Azure OpenAI
resource endpoint and deployment name. The endpoint must be the HTTPS resource
root, with no API path, query string, or user information. The application
appends `openai/v1/chat/completions`.

The `AzureOpenAi` section supports these settings:

| Setting | Description |
|---|---|
| `Endpoint` | HTTPS root URL of the Azure OpenAI resource. |
| `Deployment` | Name of the deployed model in Azure, which may differ from the model name. |
| `ApiKey` | Azure OpenAI resource API key. An environment variable is preferable to storing a secret in the file. |
| `MaxOutputTokens` | Maximum output tokens per request; positive integer, default `1024`. |
| `TimeoutSeconds` | Request timeout, including reading the response body; `1`–`3600`, default `120`. |
| `ImageDetail` | Image detail level: `auto`, `low`, or `high`; default `high`. |
| `MaxImagesPerPage` | Maximum images submitted per page; positive integer, default `10`. A page exceeding the limit is not partially submitted. |

These environment variables override the corresponding settings:

| Environment variable | Configuration setting |
|---|---|
| `AZURE_OPENAI_ENDPOINT` | `AzureOpenAi.Endpoint` |
| `AZURE_OPENAI_DEPLOYMENT_NAME` | `AzureOpenAi.Deployment` |
| `AZURE_OPENAI_API_KEY` | `AzureOpenAi.ApiKey` |

Keep API keys out of version control and logs. Unknown configuration properties
are rejected.

## Processing and token accounting

1. The application validates its configuration, opens the PDF read-only, and
   checks the deployment with a small separate text request.
2. It extracts text with word positions and, where possible, embedded images.
   Each page's extracted content and metadata are sent in a separate request.
3. Progress, the AI response, and provider-reported input, output, and total
   tokens are logged per page. The final result accumulates usage from
   successfully analyzed pages.

The connectivity check and unsuccessful or incomplete page requests are
excluded from the page totals but may incur costs. Missing provider usage is
reported as unavailable or as a known subtotal; no estimated token counts are
substituted. Results can be partial after an error or cancellation, and are not
a billing total. Requests are not automatically retried.

### Limitations

- Pages are not rendered and local OCR is not performed. Vector graphics, table
  structure, clipping, annotations, and reading order may be missing or
  incomplete. Scanned pages depend on extractable embedded images and a
  model that supports image input.
- JPEG data is passed through where possible; other supported images are
  extracted as PNG. Unsupported formats such as JPEG2000 or JBIG2, masks, and
  images exceeding 25 million pixels may be omitted and reported as warnings.
- An individual submitted image is limited to 20 MiB, and the serialized request
  to 40 MiB. Exceeding either limit stops processing with an error. Pages
  without usable text or images are skipped.
- Extracted content is sent to Azure, and AI responses can appear in the logs.
  Process only documents that may be transmitted and logged.

### Exit codes

| Code | Meaning |
|---|---|
| `0` | Processing completed. |
| `1` | Processing failed. |
| `2` | Completed with skipped pages, extraction warnings, or incomplete usage information. |
| `130` | Cancelled by the user. |

## Logging

The application uses log4net for console and file logging. For information on
log4net, see the [official log4net documentation](https://logging.apache.org/log4net/).

## Tests

```shell
dotnet test PdfAnalysisTokenEstimator.Tests/PdfAnalysisTokenEstimator.Tests.csproj
```

The automated tests require neither Azure credentials nor native libraries.

## License

This project is licensed under the **Apache License 2.0**. See [LICENSE](LICENSE)
for the full license text.
