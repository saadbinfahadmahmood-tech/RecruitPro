namespace Recruit_Pro.Models;

public sealed record ScreeningRunProgress(
    string Phase, int Total, int Processed, int Saved, int Failed, int Skipped, string Message)
{
    public bool Finished => Phase is "complete" or "error";
}
