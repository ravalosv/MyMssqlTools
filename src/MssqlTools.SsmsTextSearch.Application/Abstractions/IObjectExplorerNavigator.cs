using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Application.Abstractions;

public interface IObjectExplorerNavigator
{
    Task<bool> TrySelectObjectAsync(
        ConnectionContext connection,
        SearchResultItem result,
        CancellationToken cancellationToken);
}
