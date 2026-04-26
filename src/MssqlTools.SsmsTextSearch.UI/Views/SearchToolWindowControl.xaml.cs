using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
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
    private readonly List<int> _ddlMatchIndexes = [];
    private int _currentDdlMatchIndex = -1;
    private string _currentDdlText = string.Empty;

    public SearchToolWindowControl(SearchViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += OnLoaded;
        PreviewKeyDown += OnPreviewKeyDown;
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
            if (_viewModel.HasVisibleConnection)
            {
                SearchTextBox.Focus();
            }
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
            _viewModel.SetStatusMessage("Seleccione un resultado para copiar objeto.");
            return;
        }

        Clipboard.SetText(_viewModel.SelectedResult.Location);
        _viewModel.SetStatusMessage("Objeto copiado al portapapeles.");
    }

    private void OnCopyDdlClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.SelectedResult?.DdlText))
        {
            _viewModel.SetStatusMessage("El resultado seleccionado no contiene DDL.");
            return;
        }

        Clipboard.SetText(NormalizeLineEndings(_viewModel.SelectedResult.DdlText));
        _viewModel.SetStatusMessage("DDL copiado al portapapeles.");
    }

    private void OnCopyDmlClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.SelectedResult?.DmlText))
        {
            _viewModel.SetStatusMessage("El resultado seleccionado no contiene DML.");
            return;
        }

        Clipboard.SetText(NormalizeLineEndings(_viewModel.SelectedResult.DmlText));
        _viewModel.SetStatusMessage("DML copiado al portapapeles.");
    }

    private void OnResultsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        SelectBestScriptTab(_viewModel.SelectedResult);
        RefreshDdlPreviewDocument();
        RefreshDdlSearchMatches(selectFirstMatch: !string.IsNullOrWhiteSpace(DdlSearchTextBox.Text));
    }

    private async void OnResultsDataGridMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.SelectedResult is null)
        {
            return;
        }

        DependencyObject? source = e.OriginalSource as DependencyObject;
        DataGridRow? row = FindVisualParent<DataGridRow>(source);
        if (row is null)
        {
            return;
        }

        await _viewModel.TrySelectResultInObjectExplorerAsync(CancellationToken.None);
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
            RefreshDdlPreviewDocument();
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
        RefreshDdlPreviewDocument();
    }

    private static bool PreferDml(SearchResultItem result)
    {
        return string.Equals(result.MatchType, "COLUMN", StringComparison.OrdinalIgnoreCase)
            || string.Equals(result.MatchType, "OBJECT_NAME", StringComparison.OrdinalIgnoreCase);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            if (ScriptTabControl.SelectedItem == DdlTab && DdlPreviewTextBox.IsKeyboardFocusWithin)
            {
                DdlSearchTextBox.Focus();
                DdlSearchTextBox.SelectAll();
            }
            else
            {
                SearchTextBox.Focus();
                SearchTextBox.SelectAll();
            }

            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D1)
        {
            ScriptTabControl.SelectedItem = DdlTab;
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D2)
        {
            ScriptTabControl.SelectedItem = DmlTab;
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C)
        {
            if (ResultsDataGrid.IsKeyboardFocusWithin && _viewModel.CanCopyObject)
            {
                Clipboard.SetText(_viewModel.SelectedResult!.Location);
                _viewModel.SetStatusMessage("Objeto copiado al portapapeles.");
                e.Handled = true;
            }
        }
    }

    private void OnDdlSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshDdlSearchMatches(selectFirstMatch: true);
    }

    private void OnDdlSearchTextBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;

        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
        {
            NavigateDdlMatch(-1, focusPreview: false);
            return;
        }

        NavigateDdlMatch(1, focusPreview: false);
    }

    private void OnFindPreviousDdlClick(object sender, RoutedEventArgs e)
    {
        NavigateDdlMatch(-1, focusPreview: true);
    }

    private void OnFindNextDdlClick(object sender, RoutedEventArgs e)
    {
        NavigateDdlMatch(1, focusPreview: true);
    }

    private void RefreshDdlSearchMatches(bool selectFirstMatch)
    {
        _ddlMatchIndexes.Clear();
        _currentDdlMatchIndex = -1;

        string searchText = DdlSearchTextBox.Text;
        string ddlText = _currentDdlText;
        if (string.IsNullOrWhiteSpace(searchText) || string.IsNullOrEmpty(ddlText))
        {
            RefreshDdlHighlights(focusPreview: false);
            UpdateDdlSearchCounter();
            return;
        }

        int startIndex = 0;
        while (startIndex < ddlText.Length)
        {
            int matchIndex = ddlText.IndexOf(searchText, startIndex, StringComparison.OrdinalIgnoreCase);
            if (matchIndex < 0)
            {
                break;
            }

            _ddlMatchIndexes.Add(matchIndex);
            startIndex = matchIndex + Math.Max(searchText.Length, 1);
        }

        if (_ddlMatchIndexes.Count == 0)
        {
            RefreshDdlHighlights(focusPreview: false);
            UpdateDdlSearchCounter();
            _viewModel.SetStatusMessage("No se encontraron coincidencias en el DDL.");
            return;
        }

        if (selectFirstMatch)
        {
            _currentDdlMatchIndex = 0;
            RefreshDdlHighlights(focusPreview: false);
            UpdateDdlSearchCounter();
            return;
        }

        RefreshDdlHighlights(focusPreview: false);
        UpdateDdlSearchCounter();
    }

    private void NavigateDdlMatch(int direction, bool focusPreview)
    {
        if (_ddlMatchIndexes.Count == 0)
        {
            RefreshDdlSearchMatches(selectFirstMatch: true);
            return;
        }

        _currentDdlMatchIndex = _currentDdlMatchIndex < 0
            ? 0
            : (_currentDdlMatchIndex + direction + _ddlMatchIndexes.Count) % _ddlMatchIndexes.Count;

        SelectCurrentDdlMatch(focusPreview);
    }

    private void SelectCurrentDdlMatch(bool focusPreview)
    {
        if (_currentDdlMatchIndex < 0 || _currentDdlMatchIndex >= _ddlMatchIndexes.Count)
        {
            RefreshDdlHighlights(focusPreview: false);
            UpdateDdlSearchCounter();
            return;
        }

        RefreshDdlHighlights(focusPreview);
        UpdateDdlSearchCounter();
        _viewModel.SetStatusMessage($"Coincidencia {_currentDdlMatchIndex + 1} de {_ddlMatchIndexes.Count} en DDL.");
    }

    private void UpdateDdlSearchCounter()
    {
        int current = _currentDdlMatchIndex >= 0 ? _currentDdlMatchIndex + 1 : 0;
        DdlSearchCountTextBlock.Text = $"{current} de {_ddlMatchIndexes.Count}";
    }

    private void RefreshDdlPreviewDocument()
    {
        string ddlText = _viewModel.SelectedResult?.DdlText ?? string.Empty;
        _currentDdlText = NormalizeLineEndings(ddlText);
        DdlPreviewTextBox.Document = BuildDdlDocument(_currentDdlText);
    }

    private static FlowDocument BuildDdlDocument(string ddlText)
    {
        var paragraph = new Paragraph
        {
            Margin = new Thickness(0)
        };
        paragraph.Inlines.Add(new Run(ddlText));

        return new FlowDocument(paragraph)
        {
            PagePadding = new Thickness(0),
            FontFamily = new FontFamily("Consolas")
        };
    }

    private void RefreshDdlHighlights(bool focusPreview)
    {
        DdlPreviewTextBox.Document = BuildDdlDocument(_currentDdlText);
        if (_ddlMatchIndexes.Count == 0)
        {
            return;
        }

        TextRange wholeRange = new(DdlPreviewTextBox.Document.ContentStart, DdlPreviewTextBox.Document.ContentEnd);
        wholeRange.ApplyPropertyValue(TextElement.BackgroundProperty, Brushes.Transparent);

        int matchLength = DdlSearchTextBox.Text.Length;
        for (int i = 0; i < _ddlMatchIndexes.Count; i++)
        {
            TextPointer matchStart = GetTextPointerAtOffset(DdlPreviewTextBox.Document.ContentStart, _ddlMatchIndexes[i]);
            TextPointer end = GetTextPointerAtOffset(matchStart, matchLength);
            if (matchStart is null || end is null)
            {
                continue;
            }

            var range = new TextRange(matchStart, end);
            range.ApplyPropertyValue(
                TextElement.BackgroundProperty,
                i == _currentDdlMatchIndex ? Brushes.Orange : Brushes.Yellow);
        }

        TextPointer start = GetTextPointerAtOffset(DdlPreviewTextBox.Document.ContentStart, _ddlMatchIndexes[_currentDdlMatchIndex]);
        if (start is not null)
        {
            DdlPreviewTextBox.Selection.Select(start, start);
            DdlPreviewTextBox.CaretPosition = start;
            if (focusPreview)
            {
                DdlPreviewTextBox.Focus();
            }

            DdlPreviewTextBox.CaretPosition.Paragraph?.BringIntoView();
        }
    }

    private static TextPointer GetTextPointerAtOffset(TextPointer start, int offset)
    {
        TextPointer navigator = start;
        int charsRemaining = Math.Max(offset, 0);

        while (navigator is not null)
        {
            if (navigator.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text)
            {
                string textRun = navigator.GetTextInRun(LogicalDirection.Forward);
                if (charsRemaining <= textRun.Length)
                {
                    return navigator.GetPositionAtOffset(charsRemaining, LogicalDirection.Forward) ?? navigator;
                }

                charsRemaining -= textRun.Length;
            }

            TextPointer next = navigator.GetNextContextPosition(LogicalDirection.Forward);
            if (next is null)
            {
                break;
            }

            navigator = next;
        }

        return start.DocumentEnd;
    }

    private static T? FindVisualParent<T>(DependencyObject? source)
        where T : DependencyObject
    {
        DependencyObject? current = source;
        while (current is not null)
        {
            if (current is T typed)
            {
                return typed;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }
}
