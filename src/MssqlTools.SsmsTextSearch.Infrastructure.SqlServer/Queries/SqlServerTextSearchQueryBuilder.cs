namespace MssqlTools.SsmsTextSearch.Infrastructure.SqlServer.Queries;

internal static class SqlServerTextSearchQueryBuilder
{
    public static string Build(bool includeColumns, bool includeDefinitions, bool caseSensitive, string[] objectTypeCodes)
    {
        string objectExpression = caseSensitive
            ? "os.ObjectName COLLATE Latin1_General_100_CS_AS"
            : "os.ObjectName";

        string columnExpression = caseSensitive
            ? "c.name COLLATE Latin1_General_100_CS_AS"
            : "c.name";

        string ddlExpression = caseSensitive
            ? "os.DdlText COLLATE Latin1_General_100_CS_AS"
            : "os.DdlText";

        string searchParameter = "@SearchText";
        string maxResultsExpression = "CASE WHEN @MaxResults IS NULL OR @MaxResults <= 0 THEN 2147483647 ELSE @MaxResults END";
        string objectTypesInExpression = BuildObjectTypesInExpression(objectTypeCodes);

        var sections = new System.Collections.Generic.List<string>();

        sections.Add($@"
SELECT
    'OBJECT_NAME' AS MatchType,
    os.ObjectType,
    os.SchemaName,
    os.ObjectName,
    os.ObjectName AS MatchText,
    os.Location,
    os.DdlText,
    os.DmlText
FROM ObjectScripts os
WHERE NOT EXISTS
(
    SELECT 1
    FROM SearchTerms st
    WHERE {objectExpression} NOT LIKE N'%' + st.Term + N'%'
)");

        if (includeColumns)
        {
            sections.Add($@"
SELECT
    'COLUMN' AS MatchType,
    os.ObjectType,
    os.SchemaName,
    os.ObjectName,
    c.name AS MatchText,
    os.Location + '.' + QUOTENAME(c.name) AS Location,
    os.DdlText,
    os.DmlText
FROM sys.columns c
INNER JOIN ObjectScripts os ON os.ObjectId = c.object_id
WHERE NOT EXISTS
(
    SELECT 1
    FROM SearchTerms st
    WHERE {columnExpression} NOT LIKE N'%' + st.Term + N'%'
)
  AND os.ObjectCode IN ('U', 'V', 'TF', 'IF')");
        }

        if (includeDefinitions)
        {
            sections.Add($@"
SELECT
    'DDL_OR_DML' AS MatchType,
    os.ObjectType,
    os.SchemaName,
    os.ObjectName,
    {searchParameter} AS MatchText,
    os.Location AS Location,
    os.DdlText,
    os.DmlText
FROM ObjectScripts os
WHERE NOT EXISTS
(
    SELECT 1
    FROM SearchTerms st
    WHERE ISNULL({ddlExpression}, N'') NOT LIKE N'%' + st.Term + N'%'
)");
        }

        string unionQuery = string.Join("\nUNION ALL\n", sections);

        return $@"
SET NOCOUNT ON;

WITH SearchTerms AS
(
    SELECT LTRIM(RTRIM(value)) AS Term
    FROM STRING_SPLIT(@SearchText, N' ')
    WHERE LTRIM(RTRIM(value)) <> N''
),
ObjectScripts AS
(
    SELECT
        o.object_id AS ObjectId,
        o.type AS ObjectCode,
        o.type_desc AS ObjectType,
        s.name AS SchemaName,
        o.name AS ObjectName,
        QUOTENAME(s.name) + '.' + QUOTENAME(o.name) AS Location,
        CASE
            WHEN o.type = 'U' THEN
                N'CREATE TABLE ' + QUOTENAME(s.name) + N'.' + QUOTENAME(o.name) + CHAR(13) + CHAR(10) + N'('
                + STUFF(
                    (
                        SELECT
                            N',' + CHAR(13) + CHAR(10) + N'    ' + QUOTENAME(c.name) + N' '
                            + CASE
                                WHEN t.name IN (N'varchar', N'char', N'varbinary', N'binary') THEN
                                    t.name + N'(' + CASE WHEN c.max_length = -1 THEN N'MAX' ELSE CONVERT(nvarchar(10), c.max_length) END + N')'
                                WHEN t.name IN (N'nvarchar', N'nchar') THEN
                                    t.name + N'(' + CASE WHEN c.max_length = -1 THEN N'MAX' ELSE CONVERT(nvarchar(10), c.max_length / 2) END + N')'
                                WHEN t.name IN (N'decimal', N'numeric') THEN
                                    t.name + N'(' + CONVERT(nvarchar(10), c.precision) + N',' + CONVERT(nvarchar(10), c.scale) + N')'
                                WHEN t.name IN (N'datetime2', N'datetimeoffset', N'time') THEN
                                    t.name + N'(' + CONVERT(nvarchar(10), c.scale) + N')'
                                ELSE t.name
                            END
                            + CASE
                                WHEN ic.object_id IS NOT NULL THEN
                                    N' IDENTITY(' + CONVERT(nvarchar(20), CONVERT(bigint, ic.seed_value))
                                    + N',' + CONVERT(nvarchar(20), CONVERT(bigint, ic.increment_value)) + N')'
                                ELSE N''
                            END
                            + CASE WHEN c.is_nullable = 1 THEN N' NULL' ELSE N' NOT NULL' END
                            + ISNULL(N' DEFAULT ' + dc.definition, N'')
                        FROM sys.columns c
                        INNER JOIN sys.types t ON t.user_type_id = c.user_type_id
                        LEFT JOIN sys.identity_columns ic ON ic.object_id = c.object_id AND ic.column_id = c.column_id
                        LEFT JOIN sys.default_constraints dc ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
                        WHERE c.object_id = o.object_id
                        ORDER BY c.column_id
                        FOR XML PATH(''), TYPE
                    ).value('.', 'nvarchar(max)'),
                    1,
                    1,
                    N''
                )
                + CHAR(13) + CHAR(10) + N');'
            ELSE m.definition
        END AS DdlText,
        CASE
            WHEN o.type = 'U' THEN
                N'SELECT TOP (1000) * FROM ' + QUOTENAME(s.name) + N'.' + QUOTENAME(o.name) + N';'
                + CHAR(13) + CHAR(10) + CHAR(13) + CHAR(10)
                + N'INSERT INTO ' + QUOTENAME(s.name) + N'.' + QUOTENAME(o.name) + N' ('
                + ISNULL(
                    STUFF(
                        (
                            SELECT N', ' + QUOTENAME(c.name)
                            FROM sys.columns c
                            WHERE c.object_id = o.object_id
                              AND c.is_identity = 0
                              AND c.is_computed = 0
                            ORDER BY c.column_id
                            FOR XML PATH(''), TYPE
                        ).value('.', 'nvarchar(max)'),
                        1,
                        2,
                        N''
                    ),
                    N''
                )
                + N') VALUES (...);'
                + CHAR(13) + CHAR(10) + CHAR(13) + CHAR(10)
                + N'UPDATE ' + QUOTENAME(s.name) + N'.' + QUOTENAME(o.name) + N' SET ... WHERE ...;'
                + CHAR(13) + CHAR(10) + CHAR(13) + CHAR(10)
                + N'DELETE FROM ' + QUOTENAME(s.name) + N'.' + QUOTENAME(o.name) + N' WHERE ...;'
            WHEN o.type = 'V' THEN
                N'SELECT TOP (1000) * FROM ' + QUOTENAME(s.name) + N'.' + QUOTENAME(o.name) + N';'
            WHEN o.type = 'P' THEN
                N'EXEC ' + QUOTENAME(s.name) + N'.' + QUOTENAME(o.name) + N';'
            WHEN o.type = 'FN' THEN
                N'SELECT ' + QUOTENAME(s.name) + N'.' + QUOTENAME(o.name) + N'(/* parametros */);'
            WHEN o.type IN ('IF', 'TF') THEN
                N'SELECT * FROM ' + QUOTENAME(s.name) + N'.' + QUOTENAME(o.name) + N'(/* parametros */);'
            ELSE NULL
        END AS DmlText
    FROM sys.objects o
    INNER JOIN sys.schemas s ON s.schema_id = o.schema_id
    LEFT JOIN sys.sql_modules m ON m.object_id = o.object_id
    WHERE o.is_ms_shipped = 0
      AND o.type IN {objectTypesInExpression}
),
SearchResults AS
(
{unionQuery}
)
SELECT TOP ({maxResultsExpression})
    MatchType,
    ObjectType,
    SchemaName,
    ObjectName,
    MatchText,
    Location,
    DdlText,
    DmlText
FROM SearchResults
ORDER BY
    CASE MatchType
        WHEN 'OBJECT_NAME' THEN 0
        WHEN 'COLUMN' THEN 1
        ELSE 2
    END,
    ObjectType,
    SchemaName,
    ObjectName,
    Location;";
    }

    private static string BuildObjectTypesInExpression(string[] objectTypeCodes)
    {
        var allowed = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
        {
            "U",
            "V",
            "P",
            "FN",
            "IF",
            "TF",
            "TR"
        };

        var distinct = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        if (objectTypeCodes is not null)
        {
            foreach (string code in objectTypeCodes)
            {
                if (string.IsNullOrWhiteSpace(code))
                {
                    continue;
                }

                string normalized = code.Trim().ToUpperInvariant();
                if (!allowed.Contains(normalized))
                {
                    continue;
                }

                distinct.Add(normalized);
            }
        }

        if (distinct.Count == 0)
        {
            distinct.Add("U");
        }

        return "('" + string.Join("','", distinct) + "')";
    }
}
