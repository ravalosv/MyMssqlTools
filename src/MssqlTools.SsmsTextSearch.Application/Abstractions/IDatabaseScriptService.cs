using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Application.Abstractions;

public interface IDatabaseScriptService
{
    Task<string> GenerateScriptAsync(DatabaseScriptRequest request, CancellationToken cancellationToken);
}
