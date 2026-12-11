using PdfAnalysisTokenEstimator.Application;
using Xunit;
using App = PdfAnalysisTokenEstimator.Application.Application;

namespace PdfAnalysisTokenEstimator.Tests;

public sealed class AccountingAndWorkflowTests
{
    private static readonly string[] SuccessfulWorkflowEvents =
        ["open", "probe", "read1", "send1", "read2", "send2", "dispose"];

    private static readonly string[] FailedProbeEvents = ["open", "probe", "dispose"];

    [Fact]
    public void MissingUsageIsNotZeroOrReconstructed()
    {
        var totals = new TokenAccumulator();
        totals.Add(new TokenUsage(10, 2, 12));
        totals.Add(new TokenUsage(5, 0, null));
        Assert.Equal(15, totals.InputTokens);
        Assert.Equal(2, totals.OutputTokens);
        Assert.Equal(12, totals.TotalTokens);
        Assert.Equal(1, totals.MissingTotalPages);
        Assert.False(totals.IsComplete);
        Assert.Contains("known subtotal", totals.ToString());
    }

    [Fact]
    public void ReportedTotalsAreNotRecomputedFromComponents()
    {
        var totals = new TokenAccumulator();
        totals.Add(new TokenUsage(3, 2, 9));
        Assert.Equal(9, totals.TotalTokens);
        Assert.True(totals.IsComplete);
    }

    [Fact]
    public async Task ProbeIsExcludedAndPagesRunSequentially()
    {
        var events = new List<string>();
        var reader = new FakeReader(events, Page(1), Page(2));
        var ai = new FakeAi(events, new PageAnalysis("summary", "stop", new TokenUsage(10, 2, 12)));
        var log = new FakeLog();

        var exit = await new App(ai, reader, log).RunAsync("test.pdf", "prompt", CancellationToken.None);

        Assert.Equal(0, exit);
        Assert.Equal(SuccessfulWorkflowEvents, events);
        Assert.Contains(log.Messages, value => value.Contains("total=24"));
        Assert.Contains(log.Messages, value => value.Contains("submitted to AI; response headers received"));
    }

    [Fact]
    public async Task MissingUsageProducesIncompleteFinalResult()
    {
        var log = new FakeLog();
        var events = new List<string>();
        var exit = await new App(new FakeAi(events, new PageAnalysis("summary", "stop", TokenUsage.Unavailable)),
            new FakeReader(events, Page(1)), log).RunAsync("test.pdf", "prompt", CancellationToken.None);

        Assert.Equal(2, exit);
        Assert.Contains(log.Messages, value => value.Contains("complete authoritative token total for the PDF is unavailable"));
    }

    [Fact]
    public async Task EmptyPageIsSkippedAndExtractionWarningIsVisible()
    {
        var events = new List<string>();
        var log = new FakeLog();
        var empty = Page(1) with
        {
            TextBlocks = [],
            Warnings = ["Unsupported image omitted."]
        };
        var ai = new FakeAi(events, new PageAnalysis("summary", "stop", new TokenUsage(10, 2, 12)));
        var exit = await new App(ai, new FakeReader(events, empty), log).RunAsync("test.pdf", "prompt", CancellationToken.None);

        Assert.Equal(2, exit);
        Assert.DoesNotContain("send1", events);
        Assert.Contains(log.Messages, value => value.Contains("Unsupported image omitted"));
        Assert.Contains(log.Messages, value => value.Contains("0/1 page(s) analyzed"));
    }

    [Fact]
    public async Task TruncatedCompletionIsLoggedButExcludedFromSuccessfulTotals()
    {
        var events = new List<string>();
        var log = new FakeLog();
        var app = new App(new FakeAi(events, new PageAnalysis("partial", "length", new TokenUsage(10, 2, 12))),
            new FakeReader(events, Page(1)), log);

        await Assert.ThrowsAsync<ProcessingException>(() => app.RunAsync("test.pdf", "prompt", CancellationToken.None));
        Assert.Contains(log.Messages, value => value.Contains("provider-reported usage: input=10"));
        Assert.Contains(log.Messages, value => value.Contains("0/1 page(s) analyzed"));
        Assert.Contains("dispose", events);
    }

    [Fact]
    public async Task FailedProbePreventsPageReadingAndDisposesPdf()
    {
        var events = new List<string>();
        var ai = new FakeAi(events, new PageAnalysis("summary", "stop", TokenUsage.Unavailable)) { FailProbe = true };
        var app = new App(ai, new FakeReader(events, Page(1)), new FakeLog());
        await Assert.ThrowsAsync<ProcessingException>(() => app.RunAsync("test.pdf", "prompt", CancellationToken.None));
        Assert.Equal(FailedProbeEvents, events);
    }

    internal static PdfPage Page(int number) => new(number, 600, 800, 0,
        [new TextBlock("Document text", new PageBounds(10, 10, 100, 20))], [], []);
}
