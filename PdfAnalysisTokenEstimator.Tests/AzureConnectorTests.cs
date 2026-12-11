using System.Net;
using System.Text;
using System.Text.Json;
using PdfAnalysisTokenEstimator.Application;
using PdfAnalysisTokenEstimator.AzureOpenAiConnector;
using Xunit;
using Connector = PdfAnalysisTokenEstimator.AzureOpenAiConnector.AzureOpenAiConnector;

namespace PdfAnalysisTokenEstimator.Tests;

public sealed class AzureConnectorTests
{
    [Fact]
    public async Task SendsTextAndImageAsIndependentPageAndPreservesProviderUsage()
    {
        using var handler = new StubHandler(async request =>
        {
            Assert.Equal("https://example.openai.azure.com/openai/v1/chat/completions", request.RequestUri!.AbsoluteUri);
            Assert.Equal("test-secret", request.Headers.GetValues("api-key").Single());
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var root = json.RootElement;
            Assert.Equal("deployment", root.GetProperty("model").GetString());
            Assert.Equal(1024, root.GetProperty("max_completion_tokens").GetInt32());
            var messages = root.GetProperty("messages");
            Assert.Equal(2, messages.GetArrayLength());
            Assert.Equal("configured prompt", messages[0].GetProperty("content").GetString());
            var content = messages[1].GetProperty("content");
            Assert.Contains("textBlocks", content[0].GetProperty("text").GetString());
            Assert.Equal("data:image/png;base64,AQID", content[2].GetProperty("image_url").GetProperty("url").GetString());
            return JsonResponse("""{"choices":[{"finish_reason":"stop","message":{"content":"summary"}}],"usage":{"prompt_tokens":10,"completion_tokens":2,"total_tokens":15}}""");
        });
        using var client = new HttpClient(handler);
        var page = AccountingAndWorkflowTests.Page(1) with
        {
            Images = [new PageImage(1, [1, 2, 3], "image/png", 1, 1, new PageBounds(0, 0, 10, 10))]
        };
        var submitted = false;
        var result = await new Connector(client, Options()).AnalyzeAsync(page, "configured prompt", () => submitted = true, CancellationToken.None);
        Assert.True(submitted);
        Assert.Equal(new TokenUsage(10, 2, 15), result.Usage);
    }

    [Theory]
    [InlineData("", null, null, null)]
    [InlineData(",\"usage\":null", null, null, null)]
    [InlineData(",\"usage\":{\"prompt_tokens\":0,\"completion_tokens\":2}", 0L, 2L, null)]
    [InlineData(",\"usage\":{\"prompt_tokens\":-1,\"completion_tokens\":\"2\",\"total_tokens\":7}", null, null, 7L)]
    public async Task MissingAndInvalidCountsStayUnavailable(string usageJson, long? input, long? output, long? total)
    {
        using var handler = new StubHandler(_ => Task.FromResult(JsonResponse(
            "{\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"content\":\"OK\"}}]" + usageJson + "}")));
        using var client = new HttpClient(handler);
        var result = await new Connector(client, Options()).VerifyConnectivityAsync(CancellationToken.None);
        Assert.Equal(new TokenUsage(input, output, total), result);
    }

    [Fact]
    public async Task HttpFailureDoesNotRetryOrExposeProviderBody()
    {
        var calls = 0;
        using var handler = new StubHandler(_ =>
        {
            calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("test-secret and arbitrary provider error")
            });
        });
        using var client = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<ProcessingException>(() => new Connector(client, Options()).VerifyConnectivityAsync(CancellationToken.None));
        Assert.Contains("401", error.Message);
        Assert.DoesNotContain("test-secret", error.Message);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task ExcessImagesFailBeforeAnyRequest()
    {
        using var handler = new StubHandler(_ => throw new InvalidOperationException("Must not send"));
        using var client = new HttpClient(handler);
        var image = new PageImage(1, [1], "image/png", 1, 1, new PageBounds(0, 0, 1, 1));
        var page = AccountingAndWorkflowTests.Page(1) with
        {
            Images = [.. Enumerable.Repeat(image, 11)]
        };
        await Assert.ThrowsAsync<ProcessingException>(() => new Connector(client, Options()).AnalyzeAsync(page, "prompt", () => { }, CancellationToken.None));
    }

    [Fact]
    public async Task CancellationIsPropagated()
    {
        using var handler = new StubHandler(_ => throw new OperationCanceledException());
        using var client = new HttpClient(handler);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new Connector(client, Options()).VerifyConnectivityAsync(cancellation.Token));
    }

    private static AzureOpenAiOptions Options() => new()
    {
        Endpoint = new Uri("https://example.openai.azure.com/"),
        ApiKey = "test-secret",
        Deployment = "deployment"
    };

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };
}
