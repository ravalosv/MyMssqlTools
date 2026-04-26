using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Application.Abstractions;

public interface IDatabaseTextSearchService
{
    Task<IReadOnlyList<SearchResultItem>> SearchAsync(SearchRequest request, CancellationToken cancellationToken);
}
