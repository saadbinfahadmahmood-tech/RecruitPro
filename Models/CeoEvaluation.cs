namespace Recruit_Pro.Models;

public sealed record CeoAccount(int Id, string Name);
public sealed record CeoInterview(int Id, string Position, DateTime PanelDate, DateTime? CeoDate);
public sealed record CeoCandidate(int ApplicationId, string Cnic, string Name, int PanelCount,
    decimal Qualification, decimal Experience, decimal Administrative, decimal Knowledge,
    decimal Appearance, decimal Communication, string? Decision, string? Comments, DateTime? DecidedAtUtc)
{
    public decimal Total => Qualification + Experience + Administrative + Knowledge + Appearance + Communication;
}

public sealed record CeoDecision(string Decision, string Comments, string Actor, DateTime DecidedAtUtc);

public sealed record CeoDashboard(IReadOnlyList<CeoInterview> Interviews, int? SelectedInterview,
    IReadOnlyList<CeoCandidate> Candidates);

public sealed record AuditEntry(long Id, DateTime OccurredAtUtc, string Role, string ActorId, string ActorName,
    string Action, string Outcome, string Target);
