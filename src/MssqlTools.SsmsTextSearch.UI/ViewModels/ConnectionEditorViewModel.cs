using System.ComponentModel;
using System.Runtime.CompilerServices;
using MssqlTools.SsmsTextSearch.Domain.Enums;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.UI.ViewModels;

public sealed class ConnectionEditorViewModel : INotifyPropertyChanged
{
    private Guid _id = Guid.NewGuid();
    private string _connectionDisplayName = string.Empty;
    private string _serverName = string.Empty;
    private string _databaseName = string.Empty;
    private string _authenticationType = "Windows";
    private string _userName = string.Empty;
    private string _password = string.Empty;
    private string _testStatusMessage = string.Empty;
    private bool _isTestStatusError;

    public ConnectionEditorViewModel(ConnectionContext? source = null)
    {
        if (source is null)
        {
            return;
        }

        _id = source.Id;
        _connectionDisplayName = source.ConnectionDisplayName ?? string.Empty;
        _serverName = source.ServerName;
        _databaseName = source.DatabaseName;
        _authenticationType = string.IsNullOrWhiteSpace(source.AuthenticationType) ? "Windows" : source.AuthenticationType;
        _userName = source.UserName ?? string.Empty;
        _password = source.Password ?? string.Empty;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string ConnectionDisplayName
    {
        get => _connectionDisplayName;
        set
        {
            if (_connectionDisplayName == value)
            {
                return;
            }

            _connectionDisplayName = value;
            OnPropertyChanged();
            ClearTestStatus();
        }
    }

    public string ServerName
    {
        get => _serverName;
        set
        {
            if (_serverName == value)
            {
                return;
            }

            _serverName = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanSave));
            ClearTestStatus();
        }
    }

    public string DatabaseName
    {
        get => _databaseName;
        set
        {
            if (_databaseName == value)
            {
                return;
            }

            _databaseName = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanSave));
            ClearTestStatus();
        }
    }

    public string AuthenticationType
    {
        get => _authenticationType;
        set
        {
            if (_authenticationType == value)
            {
                return;
            }

            _authenticationType = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSqlAuthentication));
            OnPropertyChanged(nameof(CanSave));
            ClearTestStatus();
        }
    }

    public string UserName
    {
        get => _userName;
        set
        {
            if (_userName == value)
            {
                return;
            }

            _userName = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanSave));
            ClearTestStatus();
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (_password == value)
            {
                return;
            }

            _password = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanSave));
            ClearTestStatus();
        }
    }

    public bool IsSqlAuthentication => !string.Equals(AuthenticationType, "Windows", StringComparison.OrdinalIgnoreCase);

    public bool CanSave =>
        !string.IsNullOrWhiteSpace(ServerName)
        && !string.IsNullOrWhiteSpace(DatabaseName)
        && (!IsSqlAuthentication
            || (!string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrWhiteSpace(Password)));

    public string TestStatusMessage
    {
        get => _testStatusMessage;
        private set
        {
            if (_testStatusMessage == value)
            {
                return;
            }

            _testStatusMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasTestStatus));
        }
    }

    public bool HasTestStatus => !string.IsNullOrWhiteSpace(TestStatusMessage);

    public bool IsTestStatusError
    {
        get => _isTestStatusError;
        private set
        {
            if (_isTestStatusError == value)
            {
                return;
            }

            _isTestStatusError = value;
            OnPropertyChanged();
        }
    }

    public ConnectionContext BuildConnection()
    {
        return new ConnectionContext
        {
            Id = _id,
            ServerName = ServerName.Trim(),
            DatabaseName = DatabaseName.Trim(),
            AuthenticationType = string.IsNullOrWhiteSpace(AuthenticationType) ? "Windows" : AuthenticationType.Trim(),
            UserName = string.IsNullOrWhiteSpace(UserName) ? null : UserName.Trim(),
            Password = string.IsNullOrWhiteSpace(Password) ? null : Password,
            ConnectionDisplayName = string.IsNullOrWhiteSpace(ConnectionDisplayName) ? null : ConnectionDisplayName.Trim(),
            Source = ConnectionContextSource.SavedConnection,
            IsFromActiveEditor = false
        };
    }

    public void SetTestStatus(string message, bool isError)
    {
        IsTestStatusError = isError;
        TestStatusMessage = message;
    }

    public void ClearTestStatus()
    {
        TestStatusMessage = string.Empty;
        IsTestStatusError = false;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
