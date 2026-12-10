namespace Recruit_Pro.Models;

public sealed record LegacyImportLine(string Worksheet, int Row, string Outcome, string Message);

public sealed class LegacyImportResult
{
    public List<LegacyImportLine> Lines { get; } = [];
    public string? Token { get; set; }
    public bool Committed { get; set; }
    public bool HasErrors => Lines.Any(line => line.Outcome == "Error");
    public int NewRows => Lines.Count(line => line.Outcome == "New");
    public int SkippedRows => Lines.Count(line => line.Outcome == "Existing");
}
