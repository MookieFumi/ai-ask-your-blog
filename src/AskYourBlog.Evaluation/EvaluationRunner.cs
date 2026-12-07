namespace AskYourBlog.Evaluation;

public sealed class EvaluationRunner(IBlogApi api)
{
    // Strictly sequential: a CPU-only Ollama cannot serve several questions at once.
    public async Task<EvaluationReport> RunAsync(
        IReadOnlyList<GoldenQuestion> questions,
        CancellationToken ct,
        Action<QuestionResult>? onResult = null)
    {
        var results = new List<QuestionResult>();

        foreach (var question in questions)
        {
            var result = await RunOneAsync(question, ct);
            results.Add(result);
            onResult?.Invoke(result);
        }

        return new EvaluationReport(results);
    }

    private async Task<QuestionResult> RunOneAsync(GoldenQuestion question, CancellationToken ct)
    {
        IReadOnlyList<SearchHit> hits;
        try
        {
            hits = await api.SearchAsync(question.Question, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            return new QuestionResult(question, false, 0, false, false, false, SearchError: Describe(e));
        }

        var retrievedIds = hits.Select(h => h.PostId).ToHashSet();
        var expectedRetrieved = question.ExpectedSlugs.Any(retrievedIds.Contains);
        var bestScore = hits.Count == 0 ? 0 : hits.Max(h => h.Score);

        AskOutcome outcome;
        try
        {
            outcome = await api.AskAsync(question.Question, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            return new QuestionResult(question, expectedRetrieved, bestScore, false, false, false, AskError: Describe(e));
        }

        var citedIds = outcome.CitedUrls.Select(SlugFromUrl).ToList();
        return new QuestionResult(
            question,
            expectedRetrieved,
            bestScore,
            outcome.Found,
            question.ExpectedSlugs.Any(citedIds.Contains),
            citedIds.All(retrievedIds.Contains));
    }

    private static string Describe(Exception exception)
    {
        return exception is TaskCanceledException ? "timeout" : exception.Message;
    }

    public static string SlugFromUrl(string url)
    {
        return url.TrimEnd('/').Split('/')[^1];
    }
}
