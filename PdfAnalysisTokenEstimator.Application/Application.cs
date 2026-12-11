namespace PdfAnalysisTokenEstimator.Application;

public sealed class Application(IAiConnector ai, IPdfFileReader pdfReader, IApplicationLog log)
{
    public async Task<int> RunAsync(string pdfPath, string prompt, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var document = pdfReader.Open(pdfPath);
        if (document.PageCount == 0)
        {
            throw new ProcessingException("The PDF contains no pages.");
        }

        log.Info($"PDF opened read-only: {document.PageCount} page(s).");
        log.Info("Checking Azure deployment with a small text inference request (excluded from PDF totals).");
        var probeUsage = await ai.VerifyConnectivityAsync(cancellationToken);
        log.Info($"Azure deployment is reachable. Connectivity probe usage: {probeUsage}.");
        if (!probeUsage.IsComplete)
        {
            log.Warn("Authoritative connectivity probe usage is partly or entirely unavailable.");
        }

        log.Warn("Extraction mode: text and embedded images; no page rendering or OCR. " +
            "Reading order, clipping, vector graphics, and table structure may not be preserved.");

        var totals = new TokenAccumulator();
        var skippedPages = 0;
        var warningPages = 0;
        var finished = false;
        try
        {
            for (var pageNumber = 1; pageNumber <= document.PageCount; pageNumber++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                log.Info($"Page {pageNumber}: processing started.");
                var page = document.ReadPage(pageNumber);
                log.Info($"Page {pageNumber}: extracted {page.TextBlocks.Count} text block(s), {page.Images.Count} image(s).");
                if (page.Warnings.Count > 0)
                {
                    warningPages++;
                }

                foreach (var warning in page.Warnings)
                {
                    log.Warn($"Page {pageNumber}: {warning}");
                }

                if (!page.HasContent)
                {
                    skippedPages++;
                    log.Warn($"Page {pageNumber}: no usable text or images; skipped without an AI request. " +
                        "This page is not counted as analyzed.");
                    continue;
                }

                log.Info($"Page {pageNumber}: submitting to AI.");
                var result = await ai.AnalyzeAsync(page, prompt,
                    () => log.Info($"Page {pageNumber}: submitted to AI; response headers received."), cancellationToken);
                log.Info($"Page {pageNumber}: AI response:\n{result.Response}");
                log.Info($"Page {pageNumber}: provider-reported usage: {result.Usage}.");
                if (!result.Usage.IsComplete)
                {
                    log.Warn($"Page {pageNumber}: authoritative usage is partly or entirely unavailable; no estimate substituted.");
                }

                if (!result.IsSuccessful)
                {
                    log.Warn($"Page {pageNumber}: this request's usage is excluded from successful-page totals.");
                    throw new ProcessingException($"Page {pageNumber}: analysis did not complete normally " +
                        $"(finish reason: {result.FinishReason}). Check content filtering or increase MaxOutputTokens if truncated.");
                }

                totals.Add(result.Usage);
                log.Info($"Page {pageNumber}: analysis completed.");
            }
            finished = true;
        }
        finally
        {
            var completeCoverage = finished && totals.Pages == document.PageCount;
            log.Info($"FINAL RESULT: {totals.Pages}/{document.PageCount} page(s) analyzed successfully; " +
                $"{skippedPages} skipped; {warningPages} with extraction warnings. " +
                $"{(completeCoverage ? "Extracted-content" : "PARTIAL successful-page")} token usage: {totals}.");
            if (!completeCoverage || !totals.IsComplete)
            {
                log.Warn("A complete authoritative token total for the PDF is unavailable.");
            }

            if (warningPages > 0)
            {
                log.Warn("Usage covers only submitted content; extraction warnings indicate possible omissions.");
            }

            log.Info("Totals exclude connectivity probes and unsuccessful requests; they are not a billing total.");
        }

        return skippedPages > 0 || warningPages > 0 || !totals.IsComplete ? 2 : 0;
    }
}
