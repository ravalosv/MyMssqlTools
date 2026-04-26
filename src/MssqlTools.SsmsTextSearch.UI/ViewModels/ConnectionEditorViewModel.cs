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

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
