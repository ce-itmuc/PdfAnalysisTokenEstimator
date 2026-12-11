namespace PdfAnalysisTokenEstimator.Application;

public interface IPdfFileReader
{
    IPdfDocument Open(string path);
}
