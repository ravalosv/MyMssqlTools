namespace MssqlTools.SsmsTextSearch.Domain.Models;

public sealed class DatabaseObjectDescriptor
{
    public string? ParentSchemaName { get; set; }

    public string? ParentObjectName { get; set; }

    public string SchemaName { get; set; } = string.Empty;

    public string ObjectName { get; set; } = string.Empty;

    public string ObjectTypeCode { get; set; } = string.Empty;

    public string ObjectTypeDisplayName { get; set; } = string.Empty;

    public string Location { get; set; } = string.Empty;

    public bool SupportsDataScript
    {
        get
        {
            return string.Equals(ObjectTypeCode, "U", System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
