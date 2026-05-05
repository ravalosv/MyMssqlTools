using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Data;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Enums;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.UI.ViewModels;

public sealed class ScriptDatabaseViewModel : INotifyPropertyChanged
{
    private readonly IGenerateDatabaseScriptUseCase _generateDatabaseScriptUseCase;
    private readonly IGetDatabaseObjectsUseCase _getDatabaseObjectsUseCase;
    private readonly IConnectionContextProvider? _connectionContextProvider;
    private readonly IConnectionPersistenceService? _connectionPersistenceService;
    private readonly IScriptTextPresentationService? _scriptTextPresentationService;
    private ScriptDatabaseGenerationMode _generationMode = ScriptDatabaseGenerationMode.SchemaDdl;
    private ScriptOutputDestination _outputDestination = ScriptOutputDestination.ToolBuffer;
    private bool _isGenerating;
    private string _statusMessage = "Pantalla cargada. Seleccione una conexion y cargue los objetos.";
    private string _scriptText = string.Empty;
    private string _objectFilterText = string.Empty;
    private bool _includeTables = true;
    private bool _includeViews = true;
    private bool _includeProcedures = true;
    private bool _includeFunctions = true;
    private bool _includeTriggers = true;
    private ConnectionContext? _selectedSavedConnection;

    /// <summary>
    /// 0 conexion, 1 DDL/DML, 2 objetos, 3 destino, 4 resumen+finalizar, 5 resultado.
    /// </summary>
    private int _wizardStep;

    private bool _promptIncludeDependenciesBeforeGenerate = true;

    public ScriptDatabaseViewModel(
        IGenerateDatabaseScriptUseCase generateDatabaseScriptUseCase,
        IGetDatabaseObjectsUseCase getDatabaseObjectsUseCase,
        IConnectionContextProvider? connectionContextProvider = null,
        IConnectionPersistenceService? connectionPersistenceService = null,
        IScriptTextPresentationService? scriptTextPresentationService = null)
    {
        _generateDatabaseScriptUseCase = generateDatabaseScriptUseCase;
        _getDatabaseObjectsUseCase = getDatabaseObjectsUseCase;
        _connectionContextProvider = connectionContextProvider;
        _connectionPersistenceService = connectionPersistenceService;
        _scriptTextPresentationService = scriptTextPresentationService;

        SavedConnections = new ObservableCollection<ConnectionContext>();
        Objects = new ObservableCollection<ScriptDatabaseObjectItemViewModel>();
        VisibleObjects = CollectionViewSource.GetDefaultView(Objects);
        VisibleObjects.Filter = FilterObject;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<ConnectionContext> SavedConnections { get; }

    public ObservableCollection<ScriptDatabaseObjectItemViewModel> Objects { get; }

    public ICollectionView VisibleObjects { get; }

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

    public string ScriptText
    {
        get => _scriptText;
        private set
        {
            if (_scriptText == value)
            {
                return;
            }

            _scriptText = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanCopyScript));
        }
    }

    public string ObjectFilterText
    {
        get => _objectFilterText;
        set
        {
            if (_objectFilterText == value)
            {
                return;
            }

            _objectFilterText = value;
            OnPropertyChanged();
            RefreshObjectFilter();
        }
    }

    public bool IncludeTables
    {
        get => _includeTables;
        set
        {
            if (_includeTables == value)
            {
                return;
            }

            _includeTables = value;
            OnPropertyChanged();
            RefreshObjectFilter();
        }
    }

    public bool IncludeViews
    {
        get => _includeViews;
        set
        {
            if (_includeViews == value)
            {
                return;
            }

            _includeViews = value;
            OnPropertyChanged();
            RefreshObjectFilter();
        }
    }

    public bool IncludeProcedures
    {
        get => _includeProcedures;
        set
        {
            if (_includeProcedures == value)
            {
                return;
            }

            _includeProcedures = value;
            OnPropertyChanged();
            RefreshObjectFilter();
        }
    }

    public bool IncludeFunctions
    {
        get => _includeFunctions;
        set
        {
            if (_includeFunctions == value)
            {
                return;
            }

            _includeFunctions = value;
            OnPropertyChanged();
            RefreshObjectFilter();
        }
    }

    public bool IncludeTriggers
    {
        get => _includeTriggers;
        set
        {
            if (_includeTriggers == value)
            {
                return;
            }

            _includeTriggers = value;
            OnPropertyChanged();
            RefreshObjectFilter();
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
            OnPropertyChanged(nameof(SelectedConnectionDisplayText));
            OnPropertyChanged(nameof(CanWizardGoNextFromConnection));
            OnPropertyChanged(nameof(WizardSummaryText));
            RaiseConnectionStateChanged();
            UpdateSelectionStatus();
        }
    }

    public bool HasSelectedSavedConnection => SelectedSavedConnection is not null;

    public int WizardStep => _wizardStep;

    public bool IsWizardStepConnection => _wizardStep == 0;

    public bool IsWizardStepMode => _wizardStep == 1;

    public bool IsWizardStepObjects => _wizardStep == 2;

    public bool IsWizardStepDestination => _wizardStep == 3;

    public bool IsWizardStepSummary => _wizardStep == 4;

    public bool IsWizardStepResult => _wizardStep == 5;

    public string WizardProgressSummary => _wizardStep switch
    {
        0 => "Paso 1 de 6 — Conexion a SQL Server",
        1 => "Paso 2 de 6 — Modo: DDL o DML",
        2 => "Paso 3 de 6 — Objetos a incluir",
        3 => "Paso 4 de 6 — Destino del script",
        4 => "Paso 5 de 6 — Resumen y finalizar",
        5 => "Paso 6 de 6 — Resultado",
        _ => string.Empty
    };

    public double WizardProgressValue => _wizardStep;

    /// <summary>Texto multilinea mostrado en el paso de resumen antes de generar.</summary>
    public string WizardSummaryText => BuildWizardSummaryText();

    public bool CanWizardGoNextFromConnection => HasSelectedSavedConnection && !IsGenerating;

    public bool CanWizardGoNextFromMode => !IsGenerating;

    public bool CanWizardGoNextFromObjects => CanGenerateScript;

    public bool CanWizardGoNextFromDestination => !IsGenerating;

    public bool CanWizardFinalize => CanGenerateScript && !IsGenerating;

    public bool HasVisibleConnection => SelectedSavedConnection is not null;

    public string VisibleConnectionTitle => SelectedSavedConnection is not null
        ? "Conexion guardada seleccionada"
        : "Sin conexion disponible";

    public string VisibleConnectionDetail => SelectedSavedConnection?.ToDisplayText()
        ?? "Use 'Nueva conexion' para agregar o guardar una conexion.";

    public bool HasObjects => Objects.Count > 0;

    public bool HasSelectedObjects => Objects.Any(item => item.IsSelected);

    public int SelectedObjectCount => Objects.Count(item => item.IsSelected);

    public int SelectedDataTableCount => Objects.Count(item =>
        item.IncludeData && string.Equals(item.ObjectTypeCode, "U", StringComparison.OrdinalIgnoreCase));

    public bool IsGenerating
    {
        get => _isGenerating;
        private set
        {
            if (_isGenerating == value)
            {
                return;
            }

            _isGenerating = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanGenerateScript));
            OnPropertyChanged(nameof(CanWizardGoNextFromConnection));
            OnPropertyChanged(nameof(CanWizardGoNextFromObjects));
            OnPropertyChanged(nameof(CanWizardFinalize));
        }
    }

    /// <summary>Si es true, antes de generar se muestra la pregunta por dependencias (expansion real en F2).</summary>
    public bool PromptIncludeDependenciesBeforeGenerate
    {
        get => _promptIncludeDependenciesBeforeGenerate;
        set
        {
            if (_promptIncludeDependenciesBeforeGenerate == value)
            {
                return;
            }

            _promptIncludeDependenciesBeforeGenerate = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(WizardSummaryText));
        }
    }

    /// <summary>Respuesta de la ultima pregunta por dependencias (solo informativa hasta F2).</summary>
    public bool LastRunUserChoseIncludeDependencies { get; set; }

    public bool IsDataOnlyGeneration => _generationMode == ScriptDatabaseGenerationMode.TableData;

    public bool CanUseSsmsEditorDestination => _scriptTextPresentationService is not null;

    public bool IsSchemaGenerationMode
    {
        get => _generationMode == ScriptDatabaseGenerationMode.SchemaDdl;
        set
        {
            if (!value)
            {
                return;
            }

            if (_generationMode == ScriptDatabaseGenerationMode.SchemaDdl)
            {
                return;
            }

            _generationMode = ScriptDatabaseGenerationMode.SchemaDdl;
            NotifyGenerationModeChanged();
        }
    }

    public bool IsDataGenerationMode
    {
        get => _generationMode == ScriptDatabaseGenerationMode.TableData;
        set
        {
            if (!value)
            {
                return;
            }

            if (_generationMode == ScriptDatabaseGenerationMode.TableData)
            {
                return;
            }

            _generationMode = ScriptDatabaseGenerationMode.TableData;
            NotifyGenerationModeChanged();
        }
    }

    public bool IsOutputDestinationSqlFile
    {
        get => _outputDestination == ScriptOutputDestination.SqlFile;
        set
        {
            if (!value)
            {
                return;
            }

            if (_outputDestination == ScriptOutputDestination.SqlFile)
            {
                return;
            }

            _outputDestination = ScriptOutputDestination.SqlFile;
            NotifyOutputDestinationChanged();
        }
    }

    public bool IsOutputDestinationToolBuffer
    {
        get => _outputDestination == ScriptOutputDestination.ToolBuffer;
        set
        {
            if (!value)
            {
                return;
            }

            if (_outputDestination == ScriptOutputDestination.ToolBuffer)
            {
                return;
            }

            _outputDestination = ScriptOutputDestination.ToolBuffer;
            NotifyOutputDestinationChanged();
        }
    }

    public bool IsOutputDestinationSsmsQuery
    {
        get => _outputDestination == ScriptOutputDestination.SsmsQueryWindow;
        set
        {
            if (!value)
            {
                return;
            }

            if (_scriptTextPresentationService is null)
            {
                _outputDestination = ScriptOutputDestination.ToolBuffer;
                NotifyOutputDestinationChanged();
                return;
            }

            if (_outputDestination == ScriptOutputDestination.SsmsQueryWindow)
            {
                return;
            }

            _outputDestination = ScriptOutputDestination.SsmsQueryWindow;
            NotifyOutputDestinationChanged();
        }
    }

    public bool CanGenerateScript
    {
        get
        {
            if (IsGenerating)
            {
                return false;
            }

            if (_generationMode == ScriptDatabaseGenerationMode.SchemaDdl)
            {
                return HasSelectedObjects;
            }

            return Objects.Any(item =>
                item.IsSelected
                && string.Equals(item.ObjectTypeCode, "U", StringComparison.OrdinalIgnoreCase)
                && item.IncludeData);
        }
    }

    public bool CanCopyScript => !string.IsNullOrWhiteSpace(ScriptText);

    public ScriptDatabaseGenerationMode GenerationMode => _generationMode;

    public ScriptOutputDestination OutputDestination => _outputDestination;

    public string SelectedConnectionDisplayText => SelectedSavedConnection?.ToDisplayText()
        ?? "Seleccione una conexion del historico o cree una nueva.";

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await LoadSavedConnectionsAsync(cancellationToken);

        if (SavedConnections.Count > 0)
        {
            SelectedSavedConnection = SavedConnections[0];
            StatusMessage = "Seleccione la conexion a utilizar y luego presione Siguiente.";
            return;
        }

        StatusMessage = "No hay conexiones guardadas. Use 'Nueva conexion' para registrar una.";
    }

    public ConnectionContext CreateConnectionDraft()
    {
        ConnectionContext source = SelectedSavedConnection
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

        SelectedSavedConnection = SavedConnections.FirstOrDefault(item => item.Id == toSave.Id)
            ?? SavedConnections.FirstOrDefault(item =>
                string.Equals(item.ServerName, toSave.ServerName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.DatabaseName, toSave.DatabaseName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.AuthenticationType, toSave.AuthenticationType, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.UserName ?? string.Empty, toSave.UserName ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            ?? SelectedSavedConnection;
        StatusMessage = $"Conexion guardada en historico: {toSave.ToDisplayText()}. Presione Siguiente para seguir.";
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
        StatusMessage = SavedConnections.Count > 0
            ? $"Conexion eliminada del historico: {deletedConnection.ToDisplayText()}."
            : "No hay conexiones guardadas. Use 'Nueva conexion' para registrar una.";
        OnPropertyChanged(nameof(SelectedConnectionDisplayText));
    }

    public async Task ContinueFromConnectionSelectionAsync(CancellationToken cancellationToken)
    {
        if (SelectedSavedConnection is null)
        {
            throw new InvalidOperationException("Debe seleccionar una conexion del historico o crear una nueva.");
        }

        await LoadObjectsAsync(cancellationToken);
        SetWizardStep(1);
        StatusMessage =
            $"Conexion: {SelectedSavedConnection.ToDisplayText()}. Elija DDL (esquema) o DML (datos) y pulse Siguiente.";
    }

    public void ReturnToConnectionSelection()
    {
        SetWizardStep(0);
        ClearObjects($"Seleccione la conexion a utilizar. Conexion actual: {SelectedConnectionDisplayText}");
    }

    public void GoNextFromModeStep()
    {
        SetWizardStep(2);
        StatusMessage = "Seleccione los objetos a incluir en el script y pulse Siguiente.";
    }

    public void GoBackFromModeStep()
    {
        ReturnToConnectionSelection();
    }

    public void GoNextFromObjectsStep()
    {
        if (!CanWizardGoNextFromObjects)
        {
            return;
        }

        SetWizardStep(3);
        StatusMessage = "Elija el destino del script generado y pulse Siguiente.";
    }

    public void GoBackFromObjectsStep()
    {
        SetWizardStep(1);
        StatusMessage = "Elija el modo de generacion (DDL o DML).";
    }

    public void GoNextFromDestinationStep()
    {
        SetWizardStep(4);
        OnPropertyChanged(nameof(WizardSummaryText));
        StatusMessage = "Revise el resumen y pulse Finalizar para generar el script.";
    }

    public void GoBackFromDestinationStep()
    {
        SetWizardStep(2);
        StatusMessage = "Seleccione los objetos a incluir en el script.";
    }

    public void GoBackFromSummaryStep()
    {
        SetWizardStep(3);
        StatusMessage = "Elija el destino del script generado.";
    }

    /// <summary>Vuelve del resultado al resumen (sin borrar el script generado).</summary>
    public void GoBackFromResultStep()
    {
        SetWizardStep(4);
        OnPropertyChanged(nameof(WizardSummaryText));
        StatusMessage = "Revise el resumen; puede volver a destino u objetos con Atras, o Finalizar de nuevo.";
    }

    public async Task LoadObjectsAsync(CancellationToken cancellationToken)
    {
        ConnectionContext effectiveConnection = BuildEffectiveConnection();
        var objects = await _getDatabaseObjectsUseCase.ExecuteAsync(effectiveConnection, cancellationToken);

        foreach (ScriptDatabaseObjectItemViewModel item in Objects)
        {
            item.PropertyChanged -= OnObjectItemPropertyChanged;
        }

        Objects.Clear();
        foreach (DatabaseObjectDescriptor item in objects)
        {
            var viewModel = new ScriptDatabaseObjectItemViewModel(item);
            viewModel.PropertyChanged += OnObjectItemPropertyChanged;
            Objects.Add(viewModel);
        }

        RefreshObjectFilter();
        RaiseObjectSelectionStateChanged();
        StatusMessage = $"{Objects.Count} objeto(s) cargados desde {effectiveConnection.ToDisplayText()}.";
    }

    public void SelectVisibleObjects(bool isSelected)
    {
        foreach (ScriptDatabaseObjectItemViewModel item in Objects)
        {
            if (!FilterObject(item))
            {
                continue;
            }

            item.IsSelected = isSelected;
        }

        RaiseObjectSelectionStateChanged();
        StatusMessage = isSelected ? "Objetos visibles marcados." : "Objetos visibles desmarcados.";
    }

    public void SetDataForVisibleTables(bool includeData)
    {
        foreach (ScriptDatabaseObjectItemViewModel item in Objects)
        {
            if (!FilterObject(item) || !item.SupportsDataScript || !item.IsSelected)
            {
                continue;
            }

            item.IncludeData = includeData;
        }

        RaiseObjectSelectionStateChanged();
        StatusMessage = includeData
            ? "Se habilitaron INSERT para las tablas visibles seleccionadas."
            : "Se removieron INSERT de las tablas visibles seleccionadas.";
    }

    public async Task GenerateScriptAsync(CancellationToken cancellationToken)
    {
        ConnectionContext effectiveConnection = BuildEffectiveConnection();

        DatabaseScriptSelection[] selectedObjects = Objects
            .Where(item => item.IsSelected)
            .Select(item => new DatabaseScriptSelection
            {
                ParentSchemaName = item.ParentSchemaName,
                ParentObjectName = item.ParentObjectName,
                SchemaName = item.SchemaName,
                ObjectName = item.ObjectName,
                ObjectTypeCode = item.ObjectTypeCode,
                IncludeData = item.IncludeData
            })
            .ToArray();

        var request = new DatabaseScriptRequest
        {
            Connection = effectiveConnection,
            SelectedObjects = selectedObjects,
            GenerationMode = _generationMode
        };

        IsGenerating = true;
        try
        {
            DatabaseScriptResponse response = await _generateDatabaseScriptUseCase.ExecuteAsync(request, cancellationToken)
                .ConfigureAwait(true);

            ScriptText = response.ScriptText;

            string dependencyNote = LastRunUserChoseIncludeDependencies
                ? " Dependencias: opcion Si (expansion automatica pendiente de F2)."
                : string.Empty;

            if (_generationMode == ScriptDatabaseGenerationMode.SchemaDdl)
            {
                StatusMessage =
                    $"DDL generado: {response.SelectedObjectCount} objeto(s).{dependencyNote}".Trim();
            }
            else
            {
                StatusMessage =
                    $"DML generado: {response.DataTableCount} tabla(s) con INSERT.{dependencyNote}".Trim();
            }

            SetWizardStep(5);
        }
        finally
        {
            IsGenerating = false;
        }
    }

    /// <summary>Marca todos los objetos cargados en el catalogo.</summary>
    public void SelectWholeDatabasePreset()
    {
        foreach (ScriptDatabaseObjectItemViewModel item in Objects)
        {
            item.IsSelected = true;
        }

        RaiseObjectSelectionStateChanged();
        StatusMessage = "Seleccion: toda la base de datos (objetos cargados).";
    }

    public void SelectAllTablesPreset()
    {
        foreach (ScriptDatabaseObjectItemViewModel item in Objects)
        {
            item.IsSelected = string.Equals(item.ObjectTypeCode, "U", StringComparison.OrdinalIgnoreCase);
        }

        RaiseObjectSelectionStateChanged();
        StatusMessage = "Seleccion: todas las tablas.";
    }

    public void SelectAllViewsPreset()
    {
        foreach (ScriptDatabaseObjectItemViewModel item in Objects)
        {
            item.IsSelected = string.Equals(item.ObjectTypeCode, "V", StringComparison.OrdinalIgnoreCase);
        }

        RaiseObjectSelectionStateChanged();
        StatusMessage = "Seleccion: todas las vistas.";
    }

    public void SelectAllProceduresPreset()
    {
        foreach (ScriptDatabaseObjectItemViewModel item in Objects)
        {
            item.IsSelected = string.Equals(item.ObjectTypeCode, "P", StringComparison.OrdinalIgnoreCase);
        }

        RaiseObjectSelectionStateChanged();
        StatusMessage = "Seleccion: todos los procedimientos almacenados.";
    }

    public void SelectAllFunctionsPreset()
    {
        foreach (ScriptDatabaseObjectItemViewModel item in Objects)
        {
            string t = item.ObjectTypeCode.ToUpperInvariant();
            item.IsSelected = t is "FN" or "IF" or "TF";
        }

        RaiseObjectSelectionStateChanged();
        StatusMessage = "Seleccion: todas las funciones.";
    }

    public void SelectAllTriggersPreset()
    {
        foreach (ScriptDatabaseObjectItemViewModel item in Objects)
        {
            item.IsSelected = string.Equals(item.ObjectTypeCode, "TR", StringComparison.OrdinalIgnoreCase);
        }

        RaiseObjectSelectionStateChanged();
        StatusMessage = "Seleccion: todos los triggers.";
    }

    private void NotifyGenerationModeChanged()
    {
        OnPropertyChanged(nameof(IsSchemaGenerationMode));
        OnPropertyChanged(nameof(IsDataGenerationMode));
        OnPropertyChanged(nameof(IsDataOnlyGeneration));
        RefreshObjectFilter();
        RaiseObjectSelectionStateChanged();
        StatusMessage = _generationMode == ScriptDatabaseGenerationMode.SchemaDdl
            ? "Modo: solo DDL (esquema)."
            : "Modo: solo DML (INSERT). Marque tablas e indique incluir datos.";
        OnPropertyChanged(nameof(WizardSummaryText));
    }

    private void NotifyOutputDestinationChanged()
    {
        OnPropertyChanged(nameof(IsOutputDestinationSqlFile));
        OnPropertyChanged(nameof(IsOutputDestinationToolBuffer));
        OnPropertyChanged(nameof(IsOutputDestinationSsmsQuery));
        OnPropertyChanged(nameof(OutputDestination));
        OnPropertyChanged(nameof(WizardSummaryText));
    }

    public Task OpenCurrentScriptInSsmsEditorAsync(CancellationToken cancellationToken)
    {
        if (_scriptTextPresentationService is null)
        {
            throw new InvalidOperationException("El host no expone apertura de editor de consultas.");
        }

        if (string.IsNullOrWhiteSpace(ScriptText))
        {
            throw new InvalidOperationException("No hay script generado para abrir.");
        }

        return _scriptTextPresentationService.ShowInNewQueryWindowAsync(ScriptText, cancellationToken);
    }

    public void SetStatusMessage(string message)
    {
        StatusMessage = message;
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

        throw new InvalidOperationException("No hay conexion disponible. Use 'Nueva conexion' o seleccione una del historico.");
    }

    private void UpdateSelectionStatus()
    {
        if (SelectedSavedConnection is not null)
        {
            StatusMessage = $"Conexion seleccionada del historico: {SelectedSavedConnection.ToDisplayText()}";
        }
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

    private void RaiseConnectionStateChanged()
    {
        OnPropertyChanged(nameof(HasVisibleConnection));
        OnPropertyChanged(nameof(VisibleConnectionTitle));
        OnPropertyChanged(nameof(VisibleConnectionDetail));
    }

    private void RaiseObjectSelectionStateChanged()
    {
        OnPropertyChanged(nameof(HasObjects));
        OnPropertyChanged(nameof(HasSelectedObjects));
        OnPropertyChanged(nameof(SelectedObjectCount));
        OnPropertyChanged(nameof(SelectedDataTableCount));
        OnPropertyChanged(nameof(CanGenerateScript));
        OnPropertyChanged(nameof(CanWizardGoNextFromObjects));
        OnPropertyChanged(nameof(CanWizardFinalize));
        OnPropertyChanged(nameof(WizardSummaryText));
    }

    private void RefreshObjectFilter()
    {
        VisibleObjects.Refresh();
        OnPropertyChanged(nameof(VisibleObjects));
    }

    private bool FilterObject(object obj)
    {
        if (obj is not ScriptDatabaseObjectItemViewModel item)
        {
            return false;
        }

        if (_generationMode == ScriptDatabaseGenerationMode.TableData)
        {
            if (!string.Equals(item.ObjectTypeCode, "U", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        if (!MatchesTypeFilter(item))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(ObjectFilterText))
        {
            return true;
        }

        string filterText = ObjectFilterText.Trim();
        return item.ObjectName.IndexOf(filterText, StringComparison.OrdinalIgnoreCase) >= 0
            || item.SchemaName.IndexOf(filterText, StringComparison.OrdinalIgnoreCase) >= 0
            || item.Location.IndexOf(filterText, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private bool MatchesTypeFilter(ScriptDatabaseObjectItemViewModel item)
    {
        return item.ObjectTypeCode.ToUpperInvariant() switch
        {
            "U" => IncludeTables,
            "V" => IncludeViews,
            "P" => IncludeProcedures,
            "FN" => IncludeFunctions,
            "IF" => IncludeFunctions,
            "TF" => IncludeFunctions,
            "TR" => IncludeTriggers,
            _ => false
        };
    }

    private void ClearObjects(string statusMessage)
    {
        foreach (ScriptDatabaseObjectItemViewModel item in Objects)
        {
            item.PropertyChanged -= OnObjectItemPropertyChanged;
        }

        Objects.Clear();
        ScriptText = string.Empty;
        RaiseObjectSelectionStateChanged();
        StatusMessage = statusMessage;
    }

    private void OnObjectItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ScriptDatabaseObjectItemViewModel.IsSelected)
            && e.PropertyName != nameof(ScriptDatabaseObjectItemViewModel.IncludeData))
        {
            return;
        }

        RaiseObjectSelectionStateChanged();
    }

    private void SetWizardStep(int step)
    {
        if (step < 0 || step > 5)
        {
            return;
        }

        if (_wizardStep == step)
        {
            return;
        }

        _wizardStep = step;
        OnPropertyChanged(nameof(WizardStep));
        OnPropertyChanged(nameof(IsWizardStepConnection));
        OnPropertyChanged(nameof(IsWizardStepMode));
        OnPropertyChanged(nameof(IsWizardStepObjects));
        OnPropertyChanged(nameof(IsWizardStepDestination));
        OnPropertyChanged(nameof(IsWizardStepSummary));
        OnPropertyChanged(nameof(IsWizardStepResult));
        OnPropertyChanged(nameof(WizardProgressSummary));
        OnPropertyChanged(nameof(WizardProgressValue));
        OnPropertyChanged(nameof(CanWizardGoNextFromConnection));
        OnPropertyChanged(nameof(CanWizardGoNextFromMode));
        OnPropertyChanged(nameof(CanWizardGoNextFromObjects));
        OnPropertyChanged(nameof(CanWizardGoNextFromDestination));
        OnPropertyChanged(nameof(CanWizardFinalize));
        if (step == 4)
        {
            OnPropertyChanged(nameof(WizardSummaryText));
        }
    }

    private string BuildWizardSummaryText()
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Conexion: {SelectedConnectionDisplayText}");
        builder.AppendLine(
            _generationMode == ScriptDatabaseGenerationMode.SchemaDdl
                ? "Modo: DDL (definicion de objetos / esquema)."
                : "Modo: DML (INSERT en tablas con la columna Datos marcada).");
        builder.AppendLine(
            _generationMode == ScriptDatabaseGenerationMode.SchemaDdl
                ? $"Objetos seleccionados: {SelectedObjectCount}."
                : $"Tablas con datos para INSERT: {SelectedDataTableCount} (seleccionadas con Datos = si).");
        builder.AppendLine($"Destino: {FormatOutputDestinationSummary(_outputDestination)}");
        builder.AppendLine(
            PromptIncludeDependenciesBeforeGenerate
                ? "Dependencias: se preguntara antes de generar si desea incluir dependencias no seleccionadas."
                : "Dependencias: no se preguntara; se usara solo la seleccion actual.");
        return builder.ToString().TrimEnd();
    }

    private static string FormatOutputDestinationSummary(ScriptOutputDestination destination)
    {
        return destination switch
        {
            ScriptOutputDestination.SqlFile => "Archivo .sql (se pedira la ruta al finalizar).",
            ScriptOutputDestination.ToolBuffer => "Ventana de esta herramienta (memoria).",
            ScriptOutputDestination.SsmsQueryWindow => "Nueva ventana de consulta en SSMS.",
            _ => destination.ToString()
        };
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
