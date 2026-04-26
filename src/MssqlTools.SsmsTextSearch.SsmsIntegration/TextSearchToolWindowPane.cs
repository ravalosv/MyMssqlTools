using Microsoft.VisualStudio.Shell;
using MssqlTools.SsmsTextSearch.Application.UseCases;
using MssqlTools.SsmsTextSearch.Domain.Enums;
using MssqlTools.SsmsTextSearch.Domain.Models;
using MssqlTools.SsmsTextSearch.Infrastructure.SqlServer.Services;
using MssqlTools.SsmsTextSearch.SsmsIntegration.Services;
using MssqlTools.SsmsTextSearch.UI.ViewModels;
using MssqlTools.SsmsTextSearch.UI.Views;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration;

public sealed class TextSearchToolWindowPane : ToolWindowPane
{
    public TextSearchToolWindowPane() : base(null)
    {
        Caption = "MSSQL Text Search";
        BitmapResourceID = 301;
        BitmapIndex = 1;

        var connectionResolver = new SsmsConnectionContextResolver();
        var connectionPersistence = new ConnectionHistoryPersistenceService();
        var connectionProvider = new ConnectionContextProvider(
            connectionResolver,
            connectionPersistence);
        var objectExplorerNavigator = new SsmsObjectExplorerNavigator();
        var searchService = new SqlServerDatabaseTextSearchService();
        var useCase = new SearchDatabaseTextUseCase(searchService);
        var viewModel = new SearchViewModel(useCase, connectionProvider, connectionPersistence, objectExplorerNavigator);

        Content = new SearchToolWindowControl(viewModel);
    }
}
