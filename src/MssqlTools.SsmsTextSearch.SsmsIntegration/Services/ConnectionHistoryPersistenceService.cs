using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Serialization;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Enums;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration.Services;

public sealed class ConnectionHistoryPersistenceService : IConnectionPersistenceService
{
    private static readonly object SyncRoot = new();
    private readonly string _storagePath;

    public ConnectionHistoryPersistenceService()
    {
        _storagePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MssqlTools.SsmsTextSearch",
            "connections.xml");
    }

    public Task<ConnectionContext?> GetLastAsync(CancellationToken cancellationToken)
    {
        lock (SyncRoot)
        {
            ConnectionStore store = LoadStore();
            return Task.FromResult(ToDomain(store.LastConnection, preserveSource: true));
        }
    }

    public Task SaveLastAsync(ConnectionContext context, CancellationToken cancellationToken)
    {
        lock (SyncRoot)
        {
            ConnectionStore store = LoadStore();
            store.LastConnection = ToRecord(context);
            SaveStore(store);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ConnectionContext>> GetHistoryAsync(CancellationToken cancellationToken)
    {
        lock (SyncRoot)
        {
            ConnectionStore store = LoadStore();
            var items = new List<ConnectionContext>();
            foreach (ConnectionRecord record in store.History)
            {
                ConnectionContext? connection = ToDomain(record, preserveSource: false);
                if (connection is not null)
                {
                    items.Add(connection);
                }
            }

            return Task.FromResult<IReadOnlyList<ConnectionContext>>(items);
        }
    }

    public Task SaveToHistoryAsync(ConnectionContext context, CancellationToken cancellationToken)
    {
        lock (SyncRoot)
        {
            ConnectionStore store = LoadStore();
            ConnectionContext normalizedContext = CloneWithIdentity(context);
            string key = BuildKey(normalizedContext);

            store.History.RemoveAll(item =>
                item.Id == normalizedContext.Id
                || string.Equals(BuildKey(item), key, StringComparison.OrdinalIgnoreCase));
            store.History.Insert(0, ToRecord(normalizedContext));

            if (store.History.Count > 30)
            {
                store.History.RemoveRange(30, store.History.Count - 30);
            }

            store.LastConnection = ToRecord(normalizedContext);
            SaveStore(store);
        }

        return Task.CompletedTask;
    }

    public Task DeleteFromHistoryAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        lock (SyncRoot)
        {
            ConnectionStore store = LoadStore();
            store.History.RemoveAll(item => item.Id == connectionId);
            if (store.LastConnection?.Id == connectionId)
            {
                store.LastConnection = null;
            }

            SaveStore(store);
        }

        return Task.CompletedTask;
    }

    private ConnectionStore LoadStore()
    {
        try
        {
            if (!File.Exists(_storagePath))
            {
                return new ConnectionStore();
            }

            using (var stream = File.OpenRead(_storagePath))
            {
                var serializer = new XmlSerializer(typeof(ConnectionStore));
                object? data = serializer.Deserialize(stream);
                return data as ConnectionStore ?? new ConnectionStore();
            }
        }
        catch
        {
            return new ConnectionStore();
        }
    }

    private void SaveStore(ConnectionStore store)
    {
        string? directory = Path.GetDirectoryName(_storagePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using (var stream = File.Create(_storagePath))
        {
            var serializer = new XmlSerializer(typeof(ConnectionStore));
            serializer.Serialize(stream, store);
        }
    }

    private static ConnectionRecord ToRecord(ConnectionContext context)
    {
        return new ConnectionRecord
        {
            Id = context.Id == Guid.Empty ? Guid.NewGuid() : context.Id,
            ServerName = context.ServerName,
            DatabaseName = context.DatabaseName,
            AuthenticationType = context.AuthenticationType,
            UserName = context.UserName,
            ProtectedPassword = Protect(context.Password),
            ConnectionDisplayName = string.IsNullOrWhiteSpace(context.ConnectionDisplayName)
                ? context.DisplayText
                : context.ConnectionDisplayName!,
            Source = (int)context.Source,
            IsFromActiveEditor = context.IsFromActiveEditor
        };
    }

    private static ConnectionContext? ToDomain(ConnectionRecord? record, bool preserveSource)
    {
        if (record is null || string.IsNullOrWhiteSpace(record.ServerName) || string.IsNullOrWhiteSpace(record.DatabaseName))
        {
            return null;
        }

        return new ConnectionContext
        {
            Id = record.Id == Guid.Empty ? Guid.NewGuid() : record.Id,
            ServerName = record.ServerName,
            DatabaseName = record.DatabaseName,
            AuthenticationType = string.IsNullOrWhiteSpace(record.AuthenticationType) ? "Windows" : record.AuthenticationType,
            UserName = record.UserName,
            Password = Unprotect(record.ProtectedPassword),
            ConnectionDisplayName = record.ConnectionDisplayName,
            Source = preserveSource ? (ConnectionContextSource)record.Source : ConnectionContextSource.SavedConnection,
            IsFromActiveEditor = preserveSource && record.IsFromActiveEditor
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

    private static string BuildKey(ConnectionRecord context)
    {
        return string.Join("|",
            context.ServerName ?? string.Empty,
            context.DatabaseName ?? string.Empty,
            context.AuthenticationType ?? string.Empty,
            context.UserName ?? string.Empty);
    }

    private static ConnectionContext CloneWithIdentity(ConnectionContext context)
    {
        return new ConnectionContext
        {
            Id = context.Id == Guid.Empty ? Guid.NewGuid() : context.Id,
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

    private static string Protect(string? plainText)
    {
        if (string.IsNullOrEmpty(plainText))
        {
            return string.Empty;
        }

        byte[] bytes = Encoding.UTF8.GetBytes(plainText);
        byte[] protectedBytes = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(protectedBytes);
    }

    private static string? Unprotect(string? protectedText)
    {
        if (string.IsNullOrWhiteSpace(protectedText))
        {
            return null;
        }

        try
        {
            byte[] protectedBytes = Convert.FromBase64String(protectedText);
            byte[] bytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch
        {
            return null;
        }
    }

    public sealed class ConnectionStore
    {
        public ConnectionRecord? LastConnection { get; set; }

        public List<ConnectionRecord> History { get; set; } = new();
    }

    public sealed class ConnectionRecord
    {
        public Guid Id { get; set; }

        public string ServerName { get; set; } = string.Empty;

        public string DatabaseName { get; set; } = string.Empty;

        public string AuthenticationType { get; set; } = string.Empty;

        public string? UserName { get; set; }

        public string? ProtectedPassword { get; set; }

        public string? ConnectionDisplayName { get; set; }

        public int Source { get; set; }

        public bool IsFromActiveEditor { get; set; }
    }
}
