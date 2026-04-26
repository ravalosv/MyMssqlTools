using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Application.Abstractions;

public interface IConnectionPersistenceService
{
    Task<ConnectionContext?> GetLastAsync(CancellationToken cancellationToken);

    Task SaveLastAsync(ConnectionContext context, CancellationToken cancellationToken);

    Task<IReadOnlyList<ConnectionContext>> GetHistoryAsync(CancellationToken cancellationToken);

    Task SaveToHistoryAsync(ConnectionContext context, CancellationToken cancellationToken);

    Task DeleteFromHistoryAsync(Guid connectionId, CancellationToken cancellationToken);
}
