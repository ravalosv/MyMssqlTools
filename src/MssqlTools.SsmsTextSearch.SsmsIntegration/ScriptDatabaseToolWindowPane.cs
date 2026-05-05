using Microsoft.VisualStudio.Shell;
using MssqlTools.SsmsTextSearch.Application.UseCases;
using MssqlTools.SsmsTextSearch.Infrastructure.SqlServer.Services;
using MssqlTools.SsmsTextSearch.SsmsIntegration.Services;
using MssqlTools.SsmsTextSearch.UI.ViewModels;
using MssqlTools.SsmsTextSearch.UI.Views;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration;

public sealed class ScriptDatabaseToolWindowPane : ToolWindowPane
{
    public ScriptDatabaseToolWindowPane() : base(null)
    {
        Caption = "Script DataBase";
        BitmapResourceID = 301;
        BitmapIndex = 1;

        var connectionResolver = new SsmsConnectionContextResolver();
        var connectionPersistence = new ConnectionHistoryPersistenceService();
        var connectionProvider = new ConnectionContextProvider(
            connectionResolver,
            connectionPersistence);
        var objectCatalogService = new SqlServerDatabaseObjectCatalogService();
        var getObjectsUseCase = new GetDatabaseObjectsUseCase(objectCatalogService);
        var scriptingService = new SsmsDatabaseScriptingService();
        var generateScriptUseCase = new GenerateDatabaseScriptUseCase(scriptingService);
        var scriptPresentation = new SsmsScriptTextPresentationService();
        var viewModel = new ScriptDatabaseViewModel(
            generateScriptUseCase,
            getObjectsUseCase,
            connectionProvider,
            connectionPersistence,
            scriptPresentation);

        Content = new ScriptDatabaseToolWindowControl(viewModel);
    }
}
