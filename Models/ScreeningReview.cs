namespace Recruit_Pro.Models;

public sealed record ScreeningReview(string CriteriaHash, string Result, IReadOnlyList<ScreeningAssessment> Evidence, string? AvailableRecords = null, int Version = 0, string? Model = null, DateTimeOffset? ScreenedAt = null, string? EvidenceAsOf = null, string? ShortRemarks = null, string? OllamaStatus = null)
{
    public const int CurrentVersion = 5;
    // "met", "not_met" or "pending". Reports from before verdicts existed stay pending.
    public string Verdict => Version >= CurrentVersion && OllamaStatus is "met" or "not_met" ? OllamaStatus : "pending";
}

// Status is "met", "not_met" or "unclear"; Note is the reason; Comparison is the application's own calculation.
public sealed record ScreeningAssessment(string Criterion, string Status, string? Quote, string? Note = null, string? Comparison = null, bool Optional = false);

public sealed record ScreeningDecisionEdit(int ApplicationId, int Eligibility, string? Comments, int ExpectedEligibility, string? ExpectedComments, string? CriteriaAssessment = null, string? ExpectedCriteriaReview = null, string? CriteriaHash = null);
public sealed record ScreeningDecisionBatch(int AdvertisementId, List<ScreeningDecisionEdit>? Edits);
