namespace PdfAnalysisTokenEstimator.Application;

public sealed record PdfPage(
    int Number,
    double Width,
    double Height,
    int Rotation,
    IReadOnlyList<TextBlock> TextBlocks,
    IReadOnlyList<PageImage> Images,
    IReadOnlyList<string> Warnings)
{
    public bool HasContent => TextBlocks.Any(block => !string.IsNullOrWhiteSpace(block.Text)) || Images.Count > 0;
}
