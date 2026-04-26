using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Serialization;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Enums;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Infrastructure.SqlServer.Persistence;

public sealed class InMemoryConnectionPersistenceService : IConnectionPersistenceService
{
    private static ConnectionContext? _lastConnection;
    private static readonly object SyncRoot = new();
    private static readonly string HistoryFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MssqlTools.SsmsTextSearch",
        "connection-history.xml");

    public Task<ConnectionContext?> GetLastAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(_lastConnection);
    }

    public Task SaveLastAsync(ConnectionContext context, CancellationToken cancellationToken)
    {
        _lastConnection = Clone(context);

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ConnectionContext>> GetHistoryAsync(CancellationToken cancellationToken)
    {
        lock (SyncRoot)
        {
            return Task.FromResult<IReadOnlyList<ConnectionContext>>(ReadHistoryInternal());
        }
    }

    public Task SaveToHistoryAsync(ConnectionContext context, CancellationToken cancellationToken)
    {
        lock (SyncRoot)
        {
            List<ConnectionContext> history = ReadHistoryInternal();
            ConnectionContext normalizedContext = Clone(context);
            if (normalizedContext.Id == Guid.Empty)
            {
                normalizedContext.Id = Guid.NewGuid();
            }

            string key = BuildKey(normalizedContext);
            history.RemoveAll(item =>
                item.Id == normalizedContext.Id
                || string.Equals(BuildKey(item), key, StringComparison.OrdinalIgnoreCase));

            ConnectionContext toSave = Clone(normalizedContext);
            toSave.Source = ConnectionContextSource.SavedConnection;
            toSave.IsFromActiveEditor = false;
            toSave.Password = null;
            if (string.IsNullOrWhiteSpace(toSave.ConnectionDisplayName))
            {
                toSave.ConnectionDisplayName = toSave.ToDisplayText();
            }

            history.Insert(0, toSave);
            WriteHistoryInternal(history);

            _lastConnection = Clone(toSave);
        }

        return Task.CompletedTask;
    }

    public Task DeleteFromHistoryAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        lock (SyncRoot)
        {
            List<ConnectionContext> history = ReadHistoryInternal();
            history.RemoveAll(item => item.Id == connectionId);
            WriteHistoryInternal(history);

            if (_lastConnection?.Id == connectionId)
            {
                _lastConnection = null;
            }
        }

        return Task.CompletedTask;
    }

    private static ConnectionContext Clone(ConnectionContext context)
    {
        return new ConnectionContext
        {
            Id = context.Id,
            ServerName = context.ServerName,
            DatabaseName = context.DatabaseName,
            AuthenticationType = context.AuthenticationType,
            UserName = context.UserName,
            Password = context.Password,
            ConnectionDisplayName = context.ConnectionDisplayName,
            Source = context.Source,
            IsFromActiveEditor = context.IsFromActiveEditor
        };
    }

    private static string BuildKey(ConnectionContext context)
    {
        return string.Join("|",
            context.ServerName ?? string.Empty,
            context.DatabaseName ?? string.Empty,
            context.AuthenticationType ?? string.Empty,
            context.UserName ?? string.Empty);
    }

    private static List<ConnectionContext> ReadHistoryInternal()
    {
        try
        {
            if (!File.Exists(HistoryFilePath))
            {
                return new List<ConnectionContext>();
            }

            using (var stream = File.OpenRead(HistoryFilePath))
            {
                var serializer = new XmlSerializer(typeof(List<ConnectionContext>));
                object? data = serializer.Deserialize(stream);
                var list = data as List<ConnectionContext>;
                return list ?? new List<ConnectionContext>();
            }
        }
        catch
        {
            return new List<ConnectionContext>();
        }
    }

    private static void WriteHistoryInternal(List<ConnectionContext> history)
    {
        string? directory = Path.GetDirectoryName(HistoryFilePath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            return;
        }

        Directory.CreateDirectory(directory);

        List<ConnectionContext> sanitized = history
            .Where(item =>
                !string.IsNullOrWhiteSpace(item.ServerName)
                && !string.IsNullOrWhiteSpace(item.DatabaseName))
            .Take(30)
            .Select(Clone)
            .ToList();

        foreach (ConnectionContext item in sanitized)
        {
            item.Password = null;
            item.Source = ConnectionContextSource.SavedConnection;
            item.IsFromActiveEditor = false;
            if (string.IsNullOrWhiteSpace(item.ConnectionDisplayName))
            {
                item.ConnectionDisplayName = item.ToDisplayText();
            }
        }

        using (var stream = File.Create(HistoryFilePath))
        {
            var serializer = new XmlSerializer(typeof(List<ConnectionContext>));
            serializer.Serialize(stream, sanitized);
        }
    }
}
