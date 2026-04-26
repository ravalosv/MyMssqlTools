using System;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Data.SqlClient;
using MssqlTools.SsmsTextSearch.Domain.Models;
using MssqlTools.SsmsTextSearch.UI.ViewModels;

namespace MssqlTools.SsmsTextSearch.UI.Views;

public partial class ConnectionEditorDialog : Window
{
    private readonly ConnectionEditorViewModel _viewModel;

    public ConnectionEditorDialog(ConnectionContext? initialConnection, string title = "Nueva conexion")
    {
        InitializeComponent();
        _viewModel = new ConnectionEditorViewModel(initialConnection);
        DataContext = _viewModel;
        Title = title;
        PasswordInput.Password = _viewModel.Password;
        Loaded += OnLoaded;
    }

    public ConnectionContext? SavedConnection { get; private set; }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.ServerName))
        {
            MessageBox.Show(
                "Debe indicar servidor.",
                "Nueva conexion",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (string.IsNullOrWhiteSpace(_viewModel.DatabaseName))
        {
            MessageBox.Show(
                "Debe indicar base de datos.",
                "Nueva conexion",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (!string.Equals(_viewModel.AuthenticationType, "Windows", System.StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(_viewModel.UserName))
        {
            MessageBox.Show(
                "Debe indicar usuario para autenticacion SQL.",
                "Nueva conexion",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (!string.Equals(_viewModel.AuthenticationType, "Windows", System.StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(_viewModel.Password))
        {
            MessageBox.Show(
                "Debe indicar password para autenticacion SQL.",
                "Nueva conexion",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        SavedConnection = _viewModel.BuildConnection();
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        _viewModel.Password = PasswordInput.Password;
        _viewModel.ClearTestStatus();
    }

    private async void OnTestClick(object sender, RoutedEventArgs e)
    {
        ConnectionContext? connection = TryBuildValidConnection(showMessages: true);
        if (connection is null)
        {
            return;
        }

        try
        {
            await TestConnectionAsync(connection);
            _viewModel.SetTestStatus("Conexion exitosa.", isError: false);
        }
        catch (Exception ex)
        {
            _viewModel.SetTestStatus(ex.Message, isError: true);
        }
    }

    private ConnectionContext? TryBuildValidConnection(bool showMessages)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.ServerName))
        {
            if (showMessages)
            {
                MessageBox.Show("Debe indicar servidor.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
            }

            return null;
        }

        if (string.IsNullOrWhiteSpace(_viewModel.DatabaseName))
        {
            if (showMessages)
            {
                MessageBox.Show("Debe indicar base de datos.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
            }

            return null;
        }

        if (!string.Equals(_viewModel.AuthenticationType, "Windows", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(_viewModel.UserName))
        {
            if (showMessages)
            {
                MessageBox.Show("Debe indicar usuario para autenticacion SQL.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
            }

            return null;
        }

        if (!string.Equals(_viewModel.AuthenticationType, "Windows", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(_viewModel.Password))
        {
            if (showMessages)
            {
                MessageBox.Show("Debe indicar password para autenticacion SQL.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
            }

            return null;
        }

        return _viewModel.BuildConnection();
    }

    private static async Task TestConnectionAsync(ConnectionContext connection)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = connection.ServerName,
            InitialCatalog = connection.DatabaseName,
            Encrypt = true,
            TrustServerCertificate = true,
            IntegratedSecurity = connection.IsIntegratedSecurity(),
            ConnectTimeout = 10
        };

        if (!builder.IntegratedSecurity)
        {
            builder.UserID = connection.UserName ?? string.Empty;
            builder.Password = connection.Password ?? string.Empty;
        }

        using (var sqlConnection = new SqlConnection(builder.ConnectionString))
        {
            await sqlConnection.OpenAsync();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.ServerName))
        {
            ServerNameTextBox.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(_viewModel.ConnectionDisplayName))
        {
            ConnectionNameTextBox.Focus();
            return;
        }

        ConnectionNameTextBox.Focus();
        ConnectionNameTextBox.SelectAll();
    }
}
