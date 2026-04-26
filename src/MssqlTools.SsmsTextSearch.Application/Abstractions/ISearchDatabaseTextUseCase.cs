using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Application.Abstractions;

public interface ISearchDatabaseTextUseCase
{
    Task<SearchResponse> ExecuteAsync(SearchRequest request, CancellationToken cancellationToken);
}
