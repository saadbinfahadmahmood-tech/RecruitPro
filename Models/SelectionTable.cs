namespace Recruit_Pro.Models;

public record SelectionRow(int Id, string Name, bool Selected, params string[] Details);

public record SelectionTable(
    string Id,
    string Title,
    string Description,
    string FieldName,
    string SearchLabel,
    string EmptyMessage,
    string[] Columns,
    IReadOnlyList<SelectionRow> Rows);
