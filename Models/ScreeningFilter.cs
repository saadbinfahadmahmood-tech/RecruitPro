namespace Recruit_Pro.Models;

public sealed class ScreeningFilter
{
    public string Field { get; set; } = "";
    public string Operator { get; set; } = "contains";
    public string? Value { get; set; }
}

public sealed class ScreeningFilterRequest
{
    public string Match { get; set; } = "all";
    public List<ScreeningFilter> Filters { get; set; } = [];
}
