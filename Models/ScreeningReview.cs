namespace Recruit_Pro.Models;

public sealed record ScreeningReview(string CriteriaHash, string Result, IReadOnlyList<ScreeningAssessment> Evidence);
public sealed record ScreeningAssessment(string Criterion, string Status, string? Quote);
