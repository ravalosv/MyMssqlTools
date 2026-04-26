using System;
using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Enums;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration.Services;

public sealed class ConnectionContextProvider : IConnectionContextProvider
{
    private readonly IConnectionContextResolver _connectionContextResolver;
    private readonly IConnectionPersistenceService _connectionPersistenceService;
    private readonly Func<ConnectionContext>? _manualFallbackFactory;

    public ConnectionContextProvider(
        IConnectionContextResolver connectionContextResolver,
        IConnectionPersistenceService connectionPersistenceService,
        Func<ConnectionContext>? manualFallbackFactory = null)
    {
        _connectionContextResolver = connectionContextResolver;
        _connectionPersistenceService = connectionPersistenceService;
        _manualFallbackFactory = manualFallbackFactory;
    }

    public async Task<ConnectionContext> GetCurrentAsync(CancellationToken cancellationToken)
    {
        ConnectionContext? activeContext = await _connectionContextResolver
            .TryResolveAsync(cancellationToken)
            .ConfigureAwait(false);

        if (activeContext is not null)
        {
            await _connectionPersistenceService.SaveLastAsync(activeContext, cancellationToken).ConfigureAwait(false);
            return activeContext;
        }

        ConnectionContext? savedContext = await _connectionPersistenceService
            .GetLastAsync(cancellationToken)
            .ConfigureAwait(false);

        if (savedContext is not null)
        {
            return savedContext;
        }

        if (_manualFallbackFactory is not null)
        {
            ConnectionContext manualContext = _manualFallbackFactory();
            manualContext.Source = ConnectionContextSource.Manual;
            return manualContext;
        }

        throw new InvalidOperationException("No fue posible resolver una conexion utilizable.");
    }
}
