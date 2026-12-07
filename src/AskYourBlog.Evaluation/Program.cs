using AskYourBlog.Evaluation;

// Usage: dotnet run --project src/AskYourBlog.Evaluation -- <apiBaseUrl> <goldenFile>
// Needs the AppHost running and the index populated (POST /api/v1/ingest).
// The default URL is the http profile of the API; Aspire may assign another port (see the dashboard).
var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5136";
var goldenFile = args.Length > 1 ? args[1] : "golden/golden.v1.jsonl";

using var http = new HttpClient { BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromMinutes(5) };
var questions = GoldenSetReader.Read(goldenFile);
var index = 0;
var report = await new EvaluationRunner(new HttpBlogApi(http)).RunAsync(questions, CancellationToken.None, r =>
{
    index++;
    var mark = r.HasError ? "ERR "
        : r.Question.Answerable
            ? (r.ExpectedPostRetrieved && r.CitedExpectedPost ? "OK  " : "FAIL")
            : (r.Found ? "FAIL" : "OK  ");
    var detail = r.HasError ? $"error={r.SearchError ?? r.AskError}" : $"score={r.BestScore:F3} found={r.Found}";
    Console.WriteLine($"[{index}/{questions.Count}] {mark} {detail} {r.Question.Question}");
});

Console.WriteLine();
Console.WriteLine($"questions with errors {report.ErrorCount} of {report.Results.Count} (left out of the metrics they need)");
Console.WriteLine($"recall@k             {report.RecallAtK:P0}");
Console.WriteLine($"citation hit rate    {report.CitationHitRate:P0}");
Console.WriteLine($"abstention accuracy  {report.AbstentionAccuracy:P0}");
Console.WriteLine($"citation validity    {report.CitationValidity:P0}");
Console.WriteLine($"lowest answerable score   {report.LowestAnswerableScore:F3}");
Console.WriteLine($"highest unanswerable score {report.HighestUnanswerableScore:F3}");