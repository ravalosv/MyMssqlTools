using MssqlTools.SsmsTextSearch.Domain.Enums;

namespace MssqlTools.SsmsTextSearch.Domain.Models;

public sealed class ConnectionContext
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string ServerName { get; set; } = string.Empty;

    public string DatabaseName { get; set; } = string.Empty;

    public string AuthenticationType { get; set; } = string.Empty;

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string? ConnectionDisplayName { get; set; }

    public ConnectionContextSource Source { get; set; } = ConnectionContextSource.Manual;

    public bool IsFromActiveEditor { get; set; }

    public string DisplayText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(ConnectionDisplayName))
            {
                return ConnectionDisplayName!;
            }

            string authText = IsIntegratedSecurity()
                ? "Windows"
                : string.IsNullOrWhiteSpace(UserName) ? "Sql" : UserName!;

            return $"{ServerName} / {DatabaseName} ({authText})";
        }
    }

    public bool IsIntegratedSecurity()
    {
        return string.Equals(AuthenticationType, "Windows", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(AuthenticationType, "Integrated", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(AuthenticationType, "IntegratedSecurity", System.StringComparison.OrdinalIgnoreCase);
    }

    public string ToDisplayText()
    {
        return DisplayText;
    }
}
