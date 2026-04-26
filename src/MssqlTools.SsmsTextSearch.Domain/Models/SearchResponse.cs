using System.Collections.Generic;

namespace MssqlTools.SsmsTextSearch.Domain.Models;

public sealed class SearchResponse
{
    public SearchResponse(
        IReadOnlyList<SearchResultItem> items,
        int totalCount,
        ConnectionContext connectionUsed,
        IReadOnlyList<string>? warnings = null)
    {
        Items = items;
        TotalCount = totalCount;
        ConnectionUsed = connectionUsed;
        Warnings = warnings ?? System.Array.Empty<string>();
    }

    public IReadOnlyList<SearchResultItem> Items { get; }

    public int TotalCount { get; }

    public ConnectionContext ConnectionUsed { get; }

    public IReadOnlyList<string> Warnings { get; }
}
