namespace AutoHelper.Models;

public enum StartupSourceKind
{
    Registry,
    StartupFolder
}

public sealed class StartupEntry
{
    public required string Name { get; init; }
    public required string Command { get; init; }
    public required string Source { get; init; }
    public required StartupSourceKind SourceKind { get; init; }

    // Registry: full key path like HKCU\Software\...\Run
    // Folder: full folder path
    public required string SourceLocation { get; init; }

    // For folder entries, the actual file name on disk (.lnk/.exe etc)
    public string? FileName { get; init; }

    public bool Enabled { get; init; }
    public string? ResolvedPath { get; init; }
    public bool FileExists { get; init; }

    public string Status => Enabled ? "Включено" : "Отключено";
    public string FileExistsText => FileExists ? "Да" : "Нет";
}
