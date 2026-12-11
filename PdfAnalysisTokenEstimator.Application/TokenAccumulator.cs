using System.Globalization;

namespace PdfAnalysisTokenEstimator.Application;

public sealed class TokenAccumulator
{
    public int Pages
    {
        get; private set;
    }
    public long InputTokens
    {
        get; private set;
    }
    public long OutputTokens
    {
        get; private set;
    }
    public long TotalTokens
    {
        get; private set;
    }
    public int MissingInputPages
    {
        get; private set;
    }
    public int MissingOutputPages
    {
        get; private set;
    }
    public int MissingTotalPages
    {
        get; private set;
    }
    public bool IsComplete => MissingInputPages + MissingOutputPages + MissingTotalPages == 0;

    public void Add(TokenUsage usage)
    {
        if (usage.InputTokens < 0 || usage.OutputTokens < 0 || usage.TotalTokens < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(usage), "Token counts cannot be negative.");
        }

        checked
        {
            if (usage.InputTokens is { } input)
            {
                InputTokens += input;
            }
            else
            {
                MissingInputPages++;
            }

            if (usage.OutputTokens is { } output)
            {
                OutputTokens += output;
            }
            else
            {
                MissingOutputPages++;
            }

            if (usage.TotalTokens is { } total)
            {
                TotalTokens += total;
            }
            else
            {
                MissingTotalPages++;
            }

            Pages++;
        }
    }

    public override string ToString() =>
        $"input={Display(InputTokens, MissingInputPages)}, " +
        $"output={Display(OutputTokens, MissingOutputPages)}, " +
        $"total={Display(TotalTokens, MissingTotalPages)}";

    private static string Display(long value, int missing) => missing == 0
        ? value.ToString(CultureInfo.InvariantCulture)
        : $"{value} known subtotal ({missing} page(s) unavailable)";
}
