namespace AskYourBlog.Evaluation;

// SearchError / AskError hold the message of a failed call. A failed call does not abort the run:
// the question is reported as an error and left out of the metrics that need that call.
public sealed record QuestionResult(
    GoldenQuestion Question,
    bool ExpectedPostRetrieved,
    double BestScore,
    bool Found,
    bool CitedExpectedPost,
    bool CitationsAllRetrieved,
    string? SearchError = null,
    string? AskError = null)
{
    public bool HasError => SearchError is not null || AskError is not null;

    public bool Searched => SearchError is null;

    public bool Asked => SearchError is null && AskError is null;
}
