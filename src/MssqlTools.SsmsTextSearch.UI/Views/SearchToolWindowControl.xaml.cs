using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MssqlTools.SsmsTextSearch.Domain.Models;
using MssqlTools.SsmsTextSearch.UI.ViewModels;

namespace MssqlTools.SsmsTextSearch.UI.Views;

public partial class SearchToolWindowControl : UserControl
{
    private readonly SearchViewModel _viewModel;
    private bool _initialized;
    private bool _resultsExpanded;
    private GridLength _resultsRowHeight = new(2, GridUnitType.Star);
    private GridLength _previewRowHeight = new(1, GridUnitType.Star);

    public SearchToolWindowControl(SearchViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        try
        {
            await _viewModel.InitializeAsync(CancellationToken.None);
        }
        catch
        {
            // The MVP keeps working with manual connection input if host resolution is unavailable.
        }
    }

    private async void OnSearchClick(object sender, RoutedEventArgs e)
    {
        await ExecuteSearchAsync();
    }

    private async void OnSearchTextBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        await ExecuteSearchAsync();
    }

    private async void OnNewConnectionClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ConnectionEditorDialog(_viewModel.CreateConnectionDraft(), "Nueva conexion");
        bool? result = dialog.ShowDialog();
        if (result != true || dialog.SavedConnection is null)
        {
            return;
        }

        try
        {
            await _viewModel.SaveConnectionAsync(dialog.SavedConnection, CancellationToken.None);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Nueva conexion",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void OnEditConnectionClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedSavedConnection is null)
        {
            MessageBox.Show(
                "Debe seleccionar una conexion del historico.",
                "Editar conexion",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var dialog = new ConnectionEditorDialog(_viewModel.SelectedSavedConnection, "Editar conexion");
        bool? result = dialog.ShowDialog();
        if (result != true || dialog.SavedConnection is null)
        {
            return;
        }

        try
        {
            await _viewModel.SaveConnectionAsync(dialog.SavedConnection, CancellationToken.None);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Editar conexion",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void OnDeleteConnectionClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedSavedConnection is null)
        {
            MessageBox.Show(
                "Debe seleccionar una conexion del historico.",
                "Eliminar conexion",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        MessageBoxResult confirm = MessageBox.Show(
            $"Se eliminara la conexion '{_viewModel.SelectedSavedConnection.ToDisplayText()}'.",
            "Eliminar conexion",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            await _viewModel.DeleteSelectedConnectionAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Eliminar conexion",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void OnCopyLocationClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.SelectedResult?.Location))
        {
            MessageBox.Show(
                "Debe seleccionar un resultado con ubicacion.",
                "Busqueda de texto",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        Clipboard.SetText(_viewModel.SelectedResult.Location);
    }

    private void OnCopyDdlClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.SelectedResult?.DdlText))
        {
            MessageBox.Show(
                "El resultado seleccionado no contiene DDL disponible.",
                "Busqueda de texto",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        Clipboard.SetText(NormalizeLineEndings(_viewModel.SelectedResult.DdlText));
    }

    private void OnCopyDmlClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.SelectedResult?.DmlText))
        {
            MessageBox.Show(
                "El resultado seleccionado no contiene DML disponible.",
                "Busqueda de texto",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        Clipboard.SetText(NormalizeLineEndings(_viewModel.SelectedResult.DmlText));
    }

    private void OnResultsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        SelectBestScriptTab(_viewModel.SelectedResult);
    }

    private void OnToggleResultsPanelClick(object sender, RoutedEventArgs e)
    {
        _resultsExpanded = !_resultsExpanded;

        if (_resultsExpanded)
        {
            _resultsRowHeight = ResultsRow.Height;
            _previewRowHeight = PreviewRow.Height;

            ResultsRow.Height = new GridLength(1, GridUnitType.Star);
            SplitterRow.Height = new GridLength(0);
            PreviewRow.Height = new GridLength(0);
            ScriptTabControl.Visibility = Visibility.Collapsed;
            ((Button)sender).Content = "Restaurar panel";
            return;
        }

        ResultsRow.Height = _resultsRowHeight.Value > 0 ? _resultsRowHeight : new GridLength(2, GridUnitType.Star);
        SplitterRow.Height = new GridLength(6);
        PreviewRow.Height = _previewRowHeight.Value > 0 ? _previewRowHeight : new GridLength(1, GridUnitType.Star);
        ScriptTabControl.Visibility = Visibility.Visible;
        ((Button)sender).Content = "Expandir resultados";
    }

    private static string NormalizeLineEndings(string text)
    {
        return text
            .Replace("\r\n", "\n")
            .Replace("\r", "\n")
            .Replace("\n", Environment.NewLine);
    }

    private async System.Threading.Tasks.Task ExecuteSearchAsync()
    {
        try
        {
            await _viewModel.SearchAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Busqueda de texto",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void SelectBestScriptTab(SearchResultItem? result)
    {
        if (result is null)
        {
            ScriptTabControl.SelectedItem = DdlTab;
            return;
        }

        bool hasDdl = !string.IsNullOrWhiteSpace(result.DdlText);
        bool hasDml = !string.IsNullOrWhiteSpace(result.DmlText);

        if (!hasDdl && hasDml)
        {
            ScriptTabControl.SelectedItem = DmlTab;
            return;
        }

        if (hasDml && PreferDml(result))
        {
            ScriptTabControl.SelectedItem = DmlTab;
            return;
        }

        ScriptTabControl.SelectedItem = DdlTab;
    }

    private static bool PreferDml(SearchResultItem result)
    {
        return string.Equals(result.MatchType, "COLUMN", StringComparison.OrdinalIgnoreCase)
            || string.Equals(result.MatchType, "OBJECT_NAME", StringComparison.OrdinalIgnoreCase);
    }
}
