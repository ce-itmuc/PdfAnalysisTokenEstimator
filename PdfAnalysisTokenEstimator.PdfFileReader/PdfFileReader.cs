using PdfAnalysisTokenEstimator.Application;
using UglyToad.PdfPig;

namespace PdfAnalysisTokenEstimator.PdfFileReader;

public sealed class PdfFileReader : IPdfFileReader
{
    public IPdfDocument Open(string path)
    {
        if (!File.Exists(path))
        {
            throw new ProcessingException("The specified PDF file does not exist or cannot be accessed.");
        }

        FileStream? stream = null;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return new PdfPigDocument(PdfDocument.Open(stream), stream);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            stream?.Dispose();
            throw new ProcessingException("The PDF could not be opened. Check read permissions, PDF validity, and encryption; " +
                $"password-protected PDFs are not supported by this PoC ({exception.GetType().Name}).");
        }
    }
}
