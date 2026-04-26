using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Application.Validation;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Application.UseCases;

public sealed class SearchDatabaseTextUseCase : ISearchDatabaseTextUseCase
{
    private readonly IDatabaseTextSearchService _databaseTextSearchService;

    public SearchDatabaseTextUseCase(IDatabaseTextSearchService databaseTextSearchService)
    {
        _databaseTextSearchService = databaseTextSearchService;
    }

    public async Task<SearchResponse> ExecuteAsync(SearchRequest request, CancellationToken cancellationToken)
    {
        SearchRequestValidator.Validate(request);

        IReadOnlyList<SearchResultItem> items = await _databaseTextSearchService
            .SearchAsync(request, cancellationToken)
            .ConfigureAwait(false);

        return new SearchResponse(
            items,
            items.Count,
            request.Connection!,
            new string[0]);
    }
}
