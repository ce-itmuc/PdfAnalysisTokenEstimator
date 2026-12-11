using System.Globalization;

namespace PdfAnalysisTokenEstimator.Application;

public sealed record TokenUsage(long? InputTokens, long? OutputTokens, long? TotalTokens)
{
    public static TokenUsage Unavailable { get; } = new(null, null, null);

    public bool IsComplete => InputTokens.HasValue && OutputTokens.HasValue && TotalTokens.HasValue;

    public override string ToString() =>
        $"input={Display(InputTokens)}, output={Display(OutputTokens)}, total={Display(TotalTokens)}";

    private static string Display(long? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "unavailable";
}
