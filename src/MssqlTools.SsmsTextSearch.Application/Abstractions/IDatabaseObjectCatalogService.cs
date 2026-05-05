using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Application.Abstractions;

public interface IDatabaseObjectCatalogService
{
    Task<IReadOnlyList<DatabaseObjectDescriptor>> GetObjectsAsync(ConnectionContext connection, CancellationToken cancellationToken);
}
