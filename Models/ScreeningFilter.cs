namespace Recruit_Pro.Models;

public sealed class ScreeningFilter
{
    public string Field { get; set; } = "";
    public string Operator { get; set; } = "contains";
    public string? Value { get; set; }
}

public sealed class ScreeningSortLevel
{
    public string Field { get; set; } = "applicationId";
    public string Direction { get; set; } = "asc";
    public string Value { get; set; } = "lowest";
}

public sealed class ScreeningFilterRequest
{
    public string Match { get; set; } = "all";
    public string SortField { get; set; } = "applicationId";
    public string SortDirection { get; set; } = "asc";
    public string SortValue { get; set; } = "lowest";
    public List<ScreeningSortLevel> SortLevels { get; set; } = [];
    public List<ScreeningFilter> Filters { get; set; } = [];
}
