using PdfAnalysisTokenEstimator.Application;

namespace PdfAnalysisTokenEstimator.Tests;

internal sealed class FakeLog : IApplicationLog
{
    public List<string> Messages { get; } = [];

    public void Info(string message) => Messages.Add(message);
    public void Warn(string message) => Messages.Add(message);
    public void Error(string message) => Messages.Add(message);
}
