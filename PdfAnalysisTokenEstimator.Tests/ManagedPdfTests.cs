using System.Security.Cryptography;
using Xunit;
using Reader = PdfAnalysisTokenEstimator.PdfFileReader.PdfFileReader;

namespace PdfAnalysisTokenEstimator.Tests;

public sealed class ManagedPdfTests
{
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    [Fact]
    public void ExtractsTextAndScanImageWithoutChangingThePdf()
    {
        using var fixture = new PdfFixture();
        var before = SHA256.HashData(File.ReadAllBytes(fixture.Path));
        using (var document = new Reader().Open(fixture.Path))
        {
            Assert.Equal(3, document.PageCount);
            var text = document.ReadPage(1);
            Assert.Contains(text.TextBlocks, block => block.Text == "Hello");
            Assert.Empty(text.Images);

            var scan = document.ReadPage(2);
            Assert.Empty(scan.TextBlocks);
            Assert.True(scan.HasContent);
            var image = Assert.Single(scan.Images);
            Assert.Equal("image/png", image.MediaType);
            Assert.Equal(PngSignature, image.Bytes.Take(8));
            Assert.Equal(1, image.PixelWidth);
            Assert.Empty(scan.Warnings);

            var unsupported = document.ReadPage(3);
            Assert.False(unsupported.HasContent);
            Assert.NotEmpty(unsupported.Warnings);
        }
        Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(fixture.Path)));
        using var exclusive = new FileStream(fixture.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
    }
}
