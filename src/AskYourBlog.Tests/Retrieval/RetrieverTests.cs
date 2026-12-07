using AskYourBlog.Api.Chunking;
using AskYourBlog.Api.Retrieval;

namespace AskYourBlog.Tests.Retrieval;

public sealed class RetrieverTests
{
    private static Hit MakeHit(string postId, int n, double score)
    {
        return new Hit(new BlogChunk { Id = $"{postId}#{n}", PostId = postId }, score);
    }

    [Fact]
    public void Diversify_limits_chunks_per_post_and_keeps_the_ranking()
    {
        var ranked = new[]
        {
            MakeHit("a", 1, 0.9), MakeHit("a", 2, 0.89), MakeHit("a", 3, 0.88), MakeHit("b", 1, 0.8), MakeHit("a", 4, 0.7), MakeHit("c", 1, 0.6)
        };

        var result = Retriever.Diversify(ranked, top: 5, maxPerPost: 2);

        Assert.Equal(["a#1", "a#2", "b#1", "c#1"], result.Select(h => h.Chunk.Id));
    }

    [Fact]
    public void Diversify_stops_at_top()
    {
        var ranked = new[] { MakeHit("a", 1, 0.9), MakeHit("b", 1, 0.8), MakeHit("c", 1, 0.7) };

        var result = Retriever.Diversify(ranked, top: 2, maxPerPost: 2);

        Assert.Equal(2, result.Count);
    }
}
