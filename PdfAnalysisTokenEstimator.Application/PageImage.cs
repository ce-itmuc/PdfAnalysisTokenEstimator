namespace PdfAnalysisTokenEstimator.Application;

public sealed record PageImage(
    int Number,
    byte[] Bytes,
    string MediaType,
    int PixelWidth,
    int PixelHeight,
    PageBounds Bounds);
