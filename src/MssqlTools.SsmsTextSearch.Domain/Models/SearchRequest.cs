namespace MssqlTools.SsmsTextSearch.Domain.Models;

public sealed class SearchRequest
{
    public string SearchText { get; set; } = string.Empty;

    public ConnectionContext? Connection { get; set; }

    public string[] ObjectTypeCodes { get; set; } = System.Array.Empty<string>();

    public bool IncludeColumns { get; set; } = true;

    public bool IncludeDefinitions { get; set; } = true;

    public bool CaseSensitive { get; set; }

    public int? MaxResults { get; set; } = 250;
}
