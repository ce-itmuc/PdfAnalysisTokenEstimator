using PdfAnalysisTokenEstimator.Application;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;

namespace PdfAnalysisTokenEstimator.PdfFileReader;

internal sealed class PdfPigDocument(PdfDocument pdf, FileStream stream) : IPdfDocument
{
    public int PageCount => pdf.NumberOfPages;

    public PdfPage ReadPage(int pageNumber)
    {
        try
        {
            var page = pdf.GetPage(pageNumber);
            var warnings = new List<string>();
            var text = page.GetWords()
                .Select(word => new TextBlock(word.Text, Bounds(word.BoundingBox))).ToList();
            if (text.Count == 0 && !string.IsNullOrWhiteSpace(page.Text))
            {
                text.Add(new TextBlock(page.Text, new PageBounds(0, 0, page.Width, page.Height)));
                warnings.Add("Word extraction failed; using raw PDF text order without word positions.");
            }

            if (page.Paths.Count > 0)
            {
                warnings.Add($"{page.Paths.Count} vector path(s) are not submitted as graphics; table lines or charts may be missing.");
            }

            if (page.GetAnnotations().Any())
            {
                warnings.Add("Annotations are present; annotation appearances are not extracted.");
            }

            if (page.Rotation.Value != 0)
            {
                warnings.Add("Page rotation is included as metadata; extracted images are not rotated or composited.");
            }

            var images = new List<PageImage>();
            var number = 0;
            foreach (var image in page.GetImages())
            {
                number++;
                try
                {
                    if (image.IsImageMask)
                    {
                        warnings.Add($"Image {number}: stencil mask omitted (requires page compositing).");
                        continue;
                    }

                    if ((long)image.WidthInSamples * image.HeightInSamples > 25_000_000)
                    {
                        warnings.Add($"Image {number}: omitted because it exceeds the PoC's 25-million-pixel extraction limit.");
                        continue;
                    }

                    if (image.MaskImage is not null)
                    {
                        warnings.Add($"Image {number}: has a mask; managed extraction may not reproduce its full appearance.");
                    }

                    byte[] bytes;
                    string mediaType;
                    var raw = image.RawMemory.Span;
                    if (raw.Length >= 3 && raw[0] == 0xff && raw[1] == 0xd8 && raw[2] == 0xff)
                    {
                        bytes = [.. raw];
                        mediaType = "image/jpeg";
                        if (image.Decode.Count > 0)
                        {
                            warnings.Add($"Image {number}: JPEG decode/color adjustments are not applied.");
                        }
                    }
                    else if (image.TryGetPng(out var pngBytes))
                    {
                        bytes = pngBytes;
                        mediaType = "image/png";
                    }
                    else
                    {
                        warnings.Add($"Image {number}: unsupported managed image decoding (for example JPEG2000/JBIG2); omitted.");
                        continue;
                    }

                    images.Add(new PageImage(number, bytes, mediaType, image.WidthInSamples,
                        image.HeightInSamples, Bounds(image.BoundingBox)));
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    warnings.Add($"Image {number}: extraction failed ({exception.GetType().Name}); omitted.");
                }
            }

            return new PdfPage(pageNumber, page.Width, page.Height, page.Rotation.Value, text, images, warnings);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new ProcessingException($"Page {pageNumber}: PDF extraction failed ({exception.GetType().Name}).");
        }
    }

    public void Dispose()
    {
        try
        {
            pdf.Dispose();
        }
        finally
        {
            stream.Dispose();
        }
    }

    private static PageBounds Bounds(PdfRectangle bounds) =>
        new(bounds.Left, bounds.Bottom, bounds.Right, bounds.Top);
}
