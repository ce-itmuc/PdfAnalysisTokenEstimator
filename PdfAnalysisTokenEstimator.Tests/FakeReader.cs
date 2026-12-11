using PdfAnalysisTokenEstimator.Application;

namespace PdfAnalysisTokenEstimator.Tests;

internal sealed class FakeReader(List<string> events, params PdfPage[] pages) : IPdfFileReader, IPdfDocument
{
    public int PageCount => pages.Length;

    public IPdfDocument Open(string path)
    {
        events.Add("open");
        return this;
    }

    public PdfPage ReadPage(int pageNumber)
    {
        events.Add($"read{pageNumber}");
        return pages[pageNumber - 1];
    }

    public void Dispose() => events.Add("dispose");
}
