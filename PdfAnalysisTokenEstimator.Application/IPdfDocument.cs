namespace PdfAnalysisTokenEstimator.Application;

public interface IPdfDocument : IDisposable
{
    int PageCount
    {
        get;
    }

    PdfPage ReadPage(int pageNumber);
}
