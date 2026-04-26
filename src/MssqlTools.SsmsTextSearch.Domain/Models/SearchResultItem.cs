namespace MssqlTools.SsmsTextSearch.Domain.Models;

public sealed class SearchResultItem
{
    public string MatchType { get; set; } = string.Empty;

    public string ObjectType { get; set; } = string.Empty;

    public string SchemaName { get; set; } = string.Empty;

    public string ObjectName { get; set; } = string.Empty;

    public string MatchText { get; set; } = string.Empty;

    public string Location { get; set; } = string.Empty;

    public string? StatementText { get; set; }

    public string? DdlText { get; set; }

    public string? DmlText { get; set; }
}
