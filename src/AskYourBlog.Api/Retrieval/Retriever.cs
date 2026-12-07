using AskYourBlog.Api.Chunking;
using Microsoft.Extensions.VectorData;

namespace AskYourBlog.Api.Retrieval;

public sealed class Retriever(
    VectorStoreCollection<string, BlogChunk> collection,
    ILogger<Retriever> logger,
    RetrievalOptions? options = null)
{
    private readonly RetrievalOptions options = options ?? new RetrievalOptions();

    public async Task<IReadOnlyList<Hit>> SearchAsync(string question, CancellationToken ct)
    {
        var candidates = new List<Hit>();

        await foreach (var result in collection.SearchAsync(question, options.Candidates, cancellationToken: ct))
        {
            candidates.Add(new Hit(result.Record, result.Score ?? 0));
        }

        var hits = Diversify(candidates, options.Top, options.MaxPerPost);

        // Visible in the Aspire dashboard: which chunks did this question retrieve, and with what score?
        logger.LogInformation(
            "Retrieved {Count} chunks for {Question}: {Chunks}",
            hits.Count,
            question,
            string.Join(" | ", hits.Select(h => $"{h.Chunk.Id}@{h.Score:F3}")));

        return hits;
    }

    // Keeps the ranking order but takes at most maxPerPost chunks from each post.
    public static IReadOnlyList<Hit> Diversify(IEnumerable<Hit> ranked, int top, int maxPerPost)
    {
        var perPost = new Dictionary<string, int>();
        var selected = new List<Hit>();

        foreach (var hit in ranked)
        {
            perPost.TryGetValue(hit.Chunk.PostId, out var count);
            if (count >= maxPerPost)
            {
                continue;
            }

            perPost[hit.Chunk.PostId] = count + 1;
            selected.Add(hit);

            if (selected.Count == top)
            {
                break;
            }
        }

        return selected;
    }
}
