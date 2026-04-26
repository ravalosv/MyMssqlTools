using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Application.Abstractions;

public interface IConnectionContextResolver
{
    Task<ConnectionContext?> TryResolveAsync(CancellationToken cancellationToken);
}
