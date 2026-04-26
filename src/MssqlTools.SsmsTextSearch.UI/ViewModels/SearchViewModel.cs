using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Enums;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.UI.ViewModels;

public sealed class SearchViewModel : INotifyPropertyChanged
{
    private readonly ISearchDatabaseTextUseCase _searchDatabaseTextUseCase;
    private readonly IConnectionContextProvider? _connectionContextProvider;
    private readonly IConnectionPersistenceService? _connectionPersistenceService;
    private string _searchText = string.Empty;
    private string _statusMessage = "Pantalla cargada. Puede usar conexion activa o una conexion guardada.";
    private bool _includeColumns = true;
    private bool _includeDefinitions = true;
    private bool _caseSensitive;
    private int _maxResults = 250;
    private SearchResultItem? _selectedResult;
    private ConnectionContext? _currentConnection;
    private ConnectionContext? _selectedSavedConnection;

    public SearchViewModel(
        ISearchDatabaseTextUseCase searchDatabaseTextUseCase,
        IConnectionContextProvider? connectionContextProvider = null,
        IConnectionPersistenceService? connectionPersistenceService = null)
    {
        _searchDatabaseTextUseCase = searchDatabaseTextUseCase;
        _connectionContextProvider = connectionContextProvider;
        _connectionPersistenceService = connectionPersistenceService;
        Results = new ObservableCollection<SearchResultItem>();
        SavedConnections = new ObservableCollection<ConnectionContext>();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
            {
                return;
            }

            _searchText = value;
            OnPropertyChanged();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (_statusMessage == value)
            {
                return;
            }

            _statusMessage = value;
            OnPropertyChanged();
        }
    }

    public bool IncludeColumns
    {
        get => _includeColumns;
        set
        {
            if (_includeColumns == value)
            {
                return;
            }

            _includeColumns = value;
            OnPropertyChanged();
        }
    }

    public bool IncludeDefinitions
    {
        get => _includeDefinitions;
        set
        {
            if (_includeDefinitions == value)
            {
                return;
            }

            _includeDefinitions = value;
            OnPropertyChanged();
        }
    }

    public bool CaseSensitive
    {
        get => _caseSensitive;
        set
        {
            if (_caseSensitive == value)
            {
                return;
            }

            _caseSensitive = value;
            OnPropertyChanged();
        }
    }

    public int MaxResults
    {
        get => _maxResults;
        set
        {
            if (_maxResults == value)
            {
                return;
            }

            _maxResults = value;
            OnPropertyChanged();
        }
    }

    public ConnectionContext? CurrentConnection
    {
        get => _currentConnection;
        private set
        {
            if (ReferenceEquals(_currentConnection, value))
            {
                return;
            }

            _currentConnection = value;
            OnPropertyChanged();
        }
    }

    public ConnectionContext? SelectedSavedConnection
    {
        get => _selectedSavedConnection;
        set
        {
            if (ReferenceEquals(_selectedSavedConnection, value))
            {
                return;
            }

            _selectedSavedConnection = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSelectedSavedConnection));
            UpdateSelectionStatus();
        }
    }

    public SearchResultItem? SelectedResult
    {
        get => _selectedResult;
        set
        {
            if (_selectedResult == value)
            {
                return;
            }

            _selectedResult = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<SearchResultItem> Results { get; }

    public ObservableCollection<ConnectionContext> SavedConnections { get; }

    public bool HasSelectedSavedConnection => SelectedSavedConnection is not null;

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await LoadSavedConnectionsAsync(cancellationToken);

        if (_connectionContextProvider is not null)
        {
            try
            {
                CurrentConnection = await _connectionContextProvider.GetCurrentAsync(cancellationToken);
            }
            catch
            {
                CurrentConnection = null;
            }
        }

        if (CurrentConnection is not null)
        {
            ConnectionContext? matchingSavedConnection = FindMatchingSavedConnection(CurrentConnection);
            if (matchingSavedConnection is not null)
            {
                SelectedSavedConnection = matchingSavedConnection;
                return;
            }

            StatusMessage = CurrentConnection.Source switch
            {
                ConnectionContextSource.ActiveEditor => $"Conexion activa detectada: {CurrentConnection.ToDisplayText()}",
                ConnectionContextSource.SavedConnection => $"Ultima conexion disponible: {CurrentConnection.ToDisplayText()}",
                _ => $"Conexion disponible: {CurrentConnection.ToDisplayText()}"
            };

            if (RequiresPassword(CurrentConnection))
            {
                StatusMessage = $"{StatusMessage}. Falta password; use 'Nueva conexion' para guardarla.";
            }
            return;
        }

        if (SavedConnections.Count > 0)
        {
            SelectedSavedConnection = SavedConnections[0];
            return;
        }

        StatusMessage = "No hay conexion activa ni conexiones guardadas. Use 'Nueva conexion'.";
    }

    public ConnectionContext CreateConnectionDraft()
    {
        ConnectionContext source = SelectedSavedConnection
            ?? CurrentConnection
            ?? new ConnectionContext
            {
                AuthenticationType = "Windows",
                Source = ConnectionContextSource.Manual,
                IsFromActiveEditor = false
            };

        return CloneConnection(source);
    }

    public async Task SaveConnectionAsync(ConnectionContext connection, CancellationToken cancellationToken)
    {
        if (_connectionPersistenceService is null)
        {
            throw new InvalidOperationException("No existe servicio de persistencia de conexiones.");
        }

        ConnectionContext toSave = CloneConnection(connection);
        toSave.ConnectionDisplayName = BuildDisplayName(toSave);
        toSave.Source = ConnectionContextSource.SavedConnection;
        toSave.IsFromActiveEditor = false;

        await _connectionPersistenceService.SaveToHistoryAsync(toSave, cancellationToken);
        await _connectionPersistenceService.SaveLastAsync(toSave, cancellationToken);
        await LoadSavedConnectionsAsync(cancellationToken);

        SelectedSavedConnection = FindMatchingSavedConnection(toSave) ?? SelectedSavedConnection;
        StatusMessage = $"Conexion guardada en historico: {toSave.ToDisplayText()}";
    }

    public async Task DeleteSelectedConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connectionPersistenceService is null)
        {
            throw new InvalidOperationException("No existe servicio de persistencia de conexiones.");
        }

        if (SelectedSavedConnection is null)
        {
            throw new InvalidOperationException("Debe seleccionar una conexion del historico.");
        }

        ConnectionContext deletedConnection = CloneConnection(SelectedSavedConnection);
        await _connectionPersistenceService.DeleteFromHistoryAsync(deletedConnection.Id, cancellationToken);
        await LoadSavedConnectionsAsync(cancellationToken);

        SelectedSavedConnection = SavedConnections.Count > 0 ? SavedConnections[0] : null;
        StatusMessage = $"Conexion eliminada del historico: {deletedConnection.ToDisplayText()}";
    }

    public async Task SearchAsync(CancellationToken cancellationToken)
    {
        ConnectionContext effectiveConnection = BuildEffectiveConnection();

        var request = new SearchRequest
        {
            SearchText = SearchText,
            Connection = effectiveConnection,
            IncludeColumns = IncludeColumns,
            IncludeDefinitions = IncludeDefinitions,
            CaseSensitive = CaseSensitive,
            MaxResults = MaxResults
        };

        SearchResponse response = await _searchDatabaseTextUseCase.ExecuteAsync(request, cancellationToken);

        Results.Clear();
        foreach (SearchResultItem item in response.Items)
        {
            Results.Add(item);
        }

        string sourceText = response.ConnectionUsed.Source switch
        {
            ConnectionContextSource.SavedConnection => "conexion guardada",
            ConnectionContextSource.ActiveEditor => "conexion activa",
            _ => "conexion manual"
        };

        StatusMessage = $"{response.TotalCount} resultado(s) en {response.ConnectionUsed.ToDisplayText()} ({sourceText})";
    }

    private async Task LoadSavedConnectionsAsync(CancellationToken cancellationToken)
    {
        SavedConnections.Clear();
        if (_connectionPersistenceService is null)
        {
            return;
        }

        var history = await _connectionPersistenceService.GetHistoryAsync(cancellationToken);
        foreach (ConnectionContext connection in history)
        {
            connection.ConnectionDisplayName = BuildDisplayName(connection);
            connection.Source = ConnectionContextSource.SavedConnection;
            connection.IsFromActiveEditor = false;
            SavedConnections.Add(connection);
        }
    }

    private ConnectionContext BuildEffectiveConnection()
    {
        if (SelectedSavedConnection is not null)
        {
            if (RequiresPassword(SelectedSavedConnection))
            {
                throw new InvalidOperationException("Conexion guardada sin password. Use 'Nueva conexion' para actualizarla.");
            }

            return CloneConnection(SelectedSavedConnection);
        }

        if (CurrentConnection is not null && HasUsableConnection(CurrentConnection))
        {
            if (RequiresPassword(CurrentConnection))
            {
                throw new InvalidOperationException("Conexion activa sin password disponible. Use 'Nueva conexion' y guardela en el historico.");
            }

            return CloneConnection(CurrentConnection);
        }

        throw new InvalidOperationException("No hay conexion disponible. Use 'Nueva conexion' o seleccione una del historico.");
    }

    private void UpdateSelectionStatus()
    {
        if (SelectedSavedConnection is not null)
        {
            StatusMessage = $"Conexion seleccionada del historico: {SelectedSavedConnection.ToDisplayText()}";
        }
    }

    private ConnectionContext? FindMatchingSavedConnection(ConnectionContext connection)
    {
        foreach (ConnectionContext savedConnection in SavedConnections)
        {
            if (Matches(savedConnection, connection))
            {
                return savedConnection;
            }
        }

        return null;
    }

    private static bool Matches(ConnectionContext left, ConnectionContext right)
    {
        return string.Equals(left.ServerName, right.ServerName, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.DatabaseName, right.DatabaseName, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.AuthenticationType, right.AuthenticationType, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.UserName ?? string.Empty, right.UserName ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasUsableConnection(ConnectionContext connection)
    {
        return !string.IsNullOrWhiteSpace(connection.ServerName)
            && !string.IsNullOrWhiteSpace(connection.DatabaseName);
    }

    private static bool RequiresPassword(ConnectionContext connection)
    {
        return !connection.IsIntegratedSecurity()
            && string.IsNullOrWhiteSpace(connection.Password);
    }

    private static string BuildDisplayName(ConnectionContext connection)
    {
        if (!string.IsNullOrWhiteSpace(connection.ConnectionDisplayName))
        {
            return connection.ConnectionDisplayName!;
        }

        string authText = connection.IsIntegratedSecurity()
            ? "Windows"
            : string.IsNullOrWhiteSpace(connection.UserName) ? "Sql" : connection.UserName!;

        return $"{connection.ServerName} / {connection.DatabaseName} ({authText})";
    }

    private static ConnectionContext CloneConnection(ConnectionContext source)
    {
        return new ConnectionContext
        {
            Id = source.Id,
            ServerName = source.ServerName,
            DatabaseName = source.DatabaseName,
            AuthenticationType = source.AuthenticationType,
            UserName = source.UserName,
            Password = source.Password,
            ConnectionDisplayName = source.ConnectionDisplayName,
            Source = source.Source,
            IsFromActiveEditor = source.IsFromActiveEditor
        };
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
