namespace AskYourBlog.Api.Retrieval;

public sealed class RetrievalOptions
{
    // Chunks handed to the model.
    public int Top { get; init; } = 6;

    // At most this many chunks per post, so a question that needs two posts sees both.
    public int MaxPerPost { get; init; } = 2;

    // Chunks fetched from the store before the per-post limit is applied.
    public int Candidates { get; init; } = 24;
}
