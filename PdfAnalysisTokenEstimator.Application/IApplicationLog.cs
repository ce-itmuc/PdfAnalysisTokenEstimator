namespace PdfAnalysisTokenEstimator.Application;

public interface IApplicationLog
{
    void Info(string message);
    void Warn(string message);
    void Error(string message);
}
