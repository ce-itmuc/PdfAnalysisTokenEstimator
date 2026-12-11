using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using PdfAnalysisTokenEstimator.Application;

namespace PdfAnalysisTokenEstimator.AzureOpenAiConnector;

public sealed class AzureOpenAiConnector(HttpClient httpClient, AzureOpenAiOptions options) : IAiConnector
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<TokenUsage> VerifyConnectivityAsync(CancellationToken cancellationToken)
    {
        var result = await SendAsync([new { role = "user", content = "Reply with OK." }],
            null, cancellationToken);
        if (!result.IsSuccessful)
        {
            throw new ProcessingException("Azure responded, but the connectivity probe did not complete normally. " +
                "Check model compatibility and MaxOutputTokens.");
        }

        return result.Usage;
    }

    public Task<PageAnalysis> AnalyzeAsync(PdfPage page, string prompt, Action onSubmitted,
        CancellationToken cancellationToken)
    {
        if (page.Images.Count > options.MaxImagesPerPage)
        {
            throw new ProcessingException($"Page {page.Number}: {page.Images.Count} images exceeds MaxImagesPerPage " +
                $"({options.MaxImagesPerPage}); no partial page was sent. Raise the limit only if your deployment supports it.");
        }

        var metadata = new
        {
            page.Number,
            page.Width,
            page.Height,
            page.Rotation,
            coordinateSystem = "Extracted PDF coordinates in points; bounds are left, bottom, right, top. " +
                "Word order is heuristic; images are extracted objects, not rendered pages.",
            page.TextBlocks,
            images = page.Images.Select(image => new
            {
                image.Number,
                image.PixelWidth,
                image.PixelHeight,
                image.Bounds
            }),
            page.Warnings
        };
        var content = new List<object>
        {
            new { type = "text", text = JsonSerializer.Serialize(metadata, JsonOptions) }
        };
        foreach (var image in page.Images)
        {
            if (image.Bytes.Length > 20 * 1024 * 1024)
            {
                throw new ProcessingException($"Page {page.Number}, image {image.Number}: exceeds the 20 MiB image limit; no request sent.");
            }

            if (image.MediaType is not ("image/jpeg" or "image/png"))
            {
                throw new ProcessingException($"Page {page.Number}: unsupported image media type.");
            }

            content.Add(new
            {
                type = "text",
                text = $"Extracted image {image.Number}:"
            });
            content.Add(new
            {
                type = "image_url",
                image_url = new
                {
                    url = $"data:{image.MediaType};base64,{Convert.ToBase64String(image.Bytes)}",
                    detail = options.ImageDetail
                }
            });
        }

        return SendAsync([
            new { role = "system", content = (object)prompt },
            new { role = "user", content = (object)content }
        ], onSubmitted, cancellationToken);
    }

    private async Task<PageAnalysis> SendAsync(object[] messages, Action? onSubmitted,
        CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            model = options.Deployment,
            messages,
            max_completion_tokens = options.MaxOutputTokens,
            stream = false
        }, JsonOptions);
        if (payload.Length > 40 * 1024 * 1024)
        {
            throw new ProcessingException("The serialized page request exceeds the PoC's 40 MiB limit; no request sent.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post,
            new Uri(options.Endpoint, "openai/v1/chat/completions"));
        request.Headers.Add("api-key", options.ApiKey);
        request.Content = new ByteArrayContent(payload);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.Timeout);

        try
        {
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            onSubmitted?.Invoke();
            if (!response.IsSuccessStatusCode)
            {
                throw new ProcessingException(HttpError(response.StatusCode));
            }

            using var body = await response.Content.ReadFromJsonAsync<JsonDocument>(timeout.Token)
                ?? throw new ProcessingException("Azure returned an empty response; token usage is unavailable.");

            var root = body.RootElement;
            var usage = root.TryGetProperty("usage", out var value) && value.ValueKind == JsonValueKind.Object
                ? new TokenUsage(ReadCount(value, "prompt_tokens"), ReadCount(value, "completion_tokens"), ReadCount(value, "total_tokens"))
                : TokenUsage.Unavailable;

            if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
            {
                return new PageAnalysis("", "missing_choices", usage);
            }

            var choice = choices[0];
            var text = "";
            if (choice.TryGetProperty("message", out var message) &&
                message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
            {
                text = content.GetString() ?? "";
            }

            var reason = choice.TryGetProperty("finish_reason", out var finish) && finish.ValueKind == JsonValueKind.String
                ? finish.GetString() : null;
            reason = reason is "stop" or "length" or "content_filter" or "tool_calls" ? reason : "unknown";
            return new PageAnalysis(text, reason, usage);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ProcessingException("Azure request timed out. No automatic retry was performed; the request may have consumed unreported tokens.");
        }
        catch (HttpRequestException)
        {
            throw new ProcessingException("Azure connection failed. Check endpoint, DNS, TLS, proxy, and network access. " +
                "No automatic retry was performed; usage for this request is unavailable.");
        }
        catch (JsonException)
        {
            throw new ProcessingException("Azure returned an unreadable completion response; token usage for this request is unavailable.");
        }
    }

    private static long? ReadCount(JsonElement usage, string name) =>
        usage.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt64(out var count) && count >= 0 ? count : null;

    private static string HttpError(HttpStatusCode status) => $"Azure returned HTTP {(int)status}. " + status switch
    {
        HttpStatusCode.Unauthorized => "Check AzureOpenAi.ApiKey (or AZURE_OPENAI_API_KEY) and the resource endpoint.",
        HttpStatusCode.Forbidden => "Check resource permissions, networking, and content policy.",
        HttpStatusCode.NotFound => "Check the resource-root endpoint, deployment name, and v1 API availability.",
        HttpStatusCode.BadRequest => "Check model support for chat completions, image inputs, context size, and max_completion_tokens.",
        HttpStatusCode.TooManyRequests => "Rate or quota limit reached. Retry the run later.",
        _ => "The inference request failed. Check Azure deployment health and request limits."
    } + " No automatic retry was performed; authoritative usage for this request is unavailable.";
}
