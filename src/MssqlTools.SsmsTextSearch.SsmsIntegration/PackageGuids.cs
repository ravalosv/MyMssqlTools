using System;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration;

internal static class PackageGuids
{
    public const string PackageString = "5D4E1E20-6C7D-4D74-A5BE-5475F78556A1";

    public const string ToolWindowPersistenceString = "8C7D9421-9C8F-4572-A659-882E0B696937";

    public static readonly Guid Package = new(PackageString);

    public static readonly Guid ToolWindowPersistence = new(ToolWindowPersistenceString);
}
