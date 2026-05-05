using System;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Application.Validation;

internal static class SearchRequestValidator
{
    public static void Validate(SearchRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.SearchText))
        {
            throw new InvalidOperationException("Debe ingresar un texto a buscar.");
        }

        if (request.SearchText.Trim().Length < 2)
        {
            throw new InvalidOperationException("El texto a buscar debe tener al menos 2 caracteres.");
        }

        if (request.ObjectTypeCodes is null || request.ObjectTypeCodes.Length == 0)
        {
            throw new InvalidOperationException("Debe seleccionar al menos un tipo de objeto.");
        }

        if (request.Connection is null
            || string.IsNullOrWhiteSpace(request.Connection.ServerName)
            || string.IsNullOrWhiteSpace(request.Connection.DatabaseName))
        {
            throw new InvalidOperationException("La conexion seleccionada no es valida.");
        }

        if (!request.IncludeColumns && !request.IncludeDefinitions)
        {
            throw new InvalidOperationException("Debe habilitar al menos un tipo de busqueda.");
        }
    }
}
