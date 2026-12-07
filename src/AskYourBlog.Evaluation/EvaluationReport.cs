namespace AskYourBlog.Evaluation;

// Retrieval metrics use the questions whose search worked; generation metrics use the questions
// whose search and ask both worked. Failed calls are counted in ErrorCount, not hidden in the ratios.
public sealed record EvaluationReport(IReadOnlyList<QuestionResult> Results)
{
    private IEnumerable<QuestionResult> Searched => Results.Where(r => r.Searched);

    private IEnumerable<QuestionResult> Asked => Results.Where(r => r.Asked);

    public int ErrorCount => Results.Count(r => r.HasError);

    // Retrieval: is an expected post among the top-k hits?
    public double RecallAtK => Ratio(Searched.Count(r => r.Question.Answerable && r.ExpectedPostRetrieved), Searched.Count(r => r.Question.Answerable));

    // Generation: did the answer cite an expected post?
    public double CitationHitRate => Ratio(Asked.Count(r => r.Question.Answerable && r.Found && r.CitedExpectedPost), Asked.Count(r => r.Question.Answerable));

    // Abstention: unanswerable questions that got "no lo sé".
    public double AbstentionAccuracy => Ratio(Asked.Count(r => !r.Question.Answerable && !r.Found), Asked.Count(r => !r.Question.Answerable));

    // Citations must point to posts that were actually retrieved.
    public double CitationValidity => Ratio(Asked.Count(r => r.CitationsAllRetrieved), Asked.Count());

    // Lowest top score among answerable questions, and highest among unanswerable ones.
    // A MinScore between the two separates them; if they overlap, no threshold is enough.
    public double? LowestAnswerableScore => Searched.Where(r => r.Question.Answerable).Select(r => (double?)r.BestScore).DefaultIfEmpty().Min();

    public double? HighestUnanswerableScore => Searched.Where(r => !r.Question.Answerable).Select(r => (double?)r.BestScore).DefaultIfEmpty().Max();

    private static double Ratio(int numerator, int denominator)
    {
        return denominator == 0 ? 0 : (double)numerator / denominator;
    }
}
