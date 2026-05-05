using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using MssqlTools.SsmsTextSearch.Domain.Enums;
using MssqlTools.SsmsTextSearch.UI.ViewModels;

namespace MssqlTools.SsmsTextSearch.UI.Views;

public partial class ScriptDatabaseToolWindowControl : UserControl
{
    private readonly ScriptDatabaseViewModel _viewModel;
    private bool _initialized;

    public ScriptDatabaseToolWindowControl(ScriptDatabaseViewModel viewModel)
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
            // Deferir hasta despues del primer repintado: evita competir con el arranque de SSMS
            // cuando la ventana de herramienta se restaura al iniciar.
            await Dispatcher.InvokeAsync(
                static () => { },
                DispatcherPriority.ApplicationIdle);

            await _viewModel.InitializeAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch
        {
            // The tool can continue working even if the host connection cannot be detected.
        }
    }

    private async void OnWizardNextFromConnectionClick(object sender, RoutedEventArgs e)
    {
        try
        {
            await _viewModel.ContinueFromConnectionSelectionAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Script DataBase",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void OnWizardBackFromModeClick(object sender, RoutedEventArgs e)
    {
        _viewModel.GoBackFromModeStep();
    }

    private void OnWizardNextFromModeClick(object sender, RoutedEventArgs e)
    {
        _viewModel.GoNextFromModeStep();
    }

    private void OnWizardBackFromObjectsClick(object sender, RoutedEventArgs e)
    {
        _viewModel.GoBackFromObjectsStep();
    }

    private void OnWizardNextFromObjectsClick(object sender, RoutedEventArgs e)
    {
        _viewModel.GoNextFromObjectsStep();
    }

    private void OnWizardBackFromDestinationClick(object sender, RoutedEventArgs e)
    {
        _viewModel.GoBackFromDestinationStep();
    }

    private void OnWizardNextFromDestinationClick(object sender, RoutedEventArgs e)
    {
        _viewModel.GoNextFromDestinationStep();
    }

    private void OnWizardBackFromSummaryClick(object sender, RoutedEventArgs e)
    {
        _viewModel.GoBackFromSummaryStep();
    }

    private void OnWizardBackFromResultClick(object sender, RoutedEventArgs e)
    {
        _viewModel.GoBackFromResultStep();
    }

    private void OnWizardNewSessionClick(object sender, RoutedEventArgs e)
    {
        _viewModel.ReturnToConnectionSelection();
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

    private void OnSelectVisibleClick(object sender, RoutedEventArgs e)
    {
        _viewModel.SelectVisibleObjects(true);
    }

    private void OnClearVisibleClick(object sender, RoutedEventArgs e)
    {
        _viewModel.SelectVisibleObjects(false);
    }

    private void OnEnableDataVisibleClick(object sender, RoutedEventArgs e)
    {
        _viewModel.SetDataForVisibleTables(true);
    }

    private void OnDisableDataVisibleClick(object sender, RoutedEventArgs e)
    {
        _viewModel.SetDataForVisibleTables(false);
    }

    private async void OnFinalizeWizardClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_viewModel.PromptIncludeDependenciesBeforeGenerate)
            {
                MessageBoxResult dependencyChoice = MessageBox.Show(
                    "¿Desea incluir dependencias que no estan seleccionadas explicitamente?\n\n"
                    + "Si: se registrara su preferencia; la expansion automatica del conjunto llegara en una version posterior (F2).\n"
                    + "No: se generara unicamente a partir de los objetos seleccionados.\n\n"
                    + "Cancelar: no generar aun.",
                    "Dependencias del script",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);
                if (dependencyChoice == MessageBoxResult.Cancel)
                {
                    return;
                }

                _viewModel.LastRunUserChoseIncludeDependencies = dependencyChoice == MessageBoxResult.Yes;
            }
            else
            {
                _viewModel.LastRunUserChoseIncludeDependencies = false;
            }

            await _viewModel.GenerateScriptAsync(CancellationToken.None).ConfigureAwait(true);

            if (_viewModel.OutputDestination == ScriptOutputDestination.SqlFile)
            {
                var saveDialog = new SaveFileDialog
                {
                    Filter = "SQL (*.sql)|*.sql|Todos los archivos (*.*)|*.*",
                    FileName = BuildSuggestedSqlFileName(_viewModel),
                    DefaultExt = ".sql",
                    AddExtension = true
                };

                bool? saved = saveDialog.ShowDialog();
                string summaryAfterGenerate = _viewModel.StatusMessage;
                if (saved == true && !string.IsNullOrWhiteSpace(saveDialog.FileName))
                {
                    var utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
                    File.WriteAllText(saveDialog.FileName, _viewModel.ScriptText, utf8Bom);
                    _viewModel.SetStatusMessage($"{summaryAfterGenerate} Archivo: {saveDialog.FileName}");
                }
                else
                {
                    _viewModel.SetStatusMessage(
                        $"{summaryAfterGenerate} (Guardado cancelado; el texto permanece en la vista previa.)");
                }
            }
            else if (_viewModel.OutputDestination == ScriptOutputDestination.SsmsQueryWindow)
            {
                await _viewModel.OpenCurrentScriptInSsmsEditorAsync(CancellationToken.None).ConfigureAwait(true);
            }

            // El paso 3 puede no estar aun en el arbol visual; no forzar Focus en hilo UI durante el mismo tick.
            _ = Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    try
                    {
                        if (!_viewModel.IsWizardStepResult || string.IsNullOrWhiteSpace(_viewModel.ScriptText))
                        {
                            return;
                        }

                        if (!ResultTextBox.IsVisible)
                        {
                            return;
                        }

                        ResultTextBox.Focus();
                        ResultTextBox.SelectAll();
                    }
                    catch
                    {
                        // ignorar si el TextBox no esta disponible
                    }
                }),
                DispatcherPriority.Loaded);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Script DataBase",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private static string BuildSuggestedSqlFileName(ScriptDatabaseViewModel viewModel)
    {
        string databaseName = viewModel.SelectedSavedConnection?.DatabaseName ?? "script";
        foreach (char invalidChar in Path.GetInvalidFileNameChars())
        {
            databaseName = databaseName.Replace(invalidChar, '_');
        }

        string suffix = viewModel.GenerationMode == ScriptDatabaseGenerationMode.SchemaDdl ? "_DDL" : "_DML";
        return $"{databaseName}{suffix}.sql";
    }

    private void OnSelectWholeDatabaseClick(object sender, RoutedEventArgs e)
    {
        _viewModel.SelectWholeDatabasePreset();
    }

    private void OnSelectAllTablesClick(object sender, RoutedEventArgs e)
    {
        _viewModel.SelectAllTablesPreset();
    }

    private void OnSelectAllViewsClick(object sender, RoutedEventArgs e)
    {
        _viewModel.SelectAllViewsPreset();
    }

    private void OnSelectAllProceduresClick(object sender, RoutedEventArgs e)
    {
        _viewModel.SelectAllProceduresPreset();
    }

    private void OnSelectAllFunctionsClick(object sender, RoutedEventArgs e)
    {
        _viewModel.SelectAllFunctionsPreset();
    }

    private void OnSelectAllTriggersClick(object sender, RoutedEventArgs e)
    {
        _viewModel.SelectAllTriggersPreset();
    }

    private void OnCopyScriptClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.ScriptText))
        {
            _viewModel.SetStatusMessage("No hay script generado para copiar.");
            return;
        }

        Clipboard.SetText(NormalizeLineEndings(_viewModel.ScriptText));
        _viewModel.SetStatusMessage("Script copiado al portapapeles.");
    }

    private static string NormalizeLineEndings(string text)
    {
        return text
            .Replace("\r\n", "\n")
            .Replace("\r", "\n")
            .Replace("\n", Environment.NewLine);
    }
}
