using AutoHelper.Models;
using Microsoft.Win32;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace AutoHelper.Services;

public static class StartupManager
{
    private const string AppStorageRoot = @"Software\AutoHelper\Disabled";

    private sealed record RegistryLocation(RegistryHive Hive, RegistryView View, string SubKey, string Label);

    private static readonly RegistryLocation[] RegistryLocations =
    [
        new(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Microsoft\Windows\CurrentVersion\Run", @"HKCU\...\Run"),
        new(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", @"HKCU\...\RunOnce"),
        new(RegistryHive.LocalMachine, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\Run", @"HKLM\...\Run (64-bit)"),
        new(RegistryHive.LocalMachine, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", @"HKLM\...\RunOnce (64-bit)"),
        new(RegistryHive.LocalMachine, RegistryView.Registry32, @"Software\Microsoft\Windows\CurrentVersion\Run", @"HKLM\...\Run (32-bit)"),
        new(RegistryHive.LocalMachine, RegistryView.Registry32, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", @"HKLM\...\RunOnce (32-bit)"),
    ];

    public static IReadOnlyList<StartupEntry> GetAll()
    {
        var list = new List<StartupEntry>();
        foreach (var loc in RegistryLocations)
        {
            ReadRegistryLocation(loc, enabled: true, list);
            ReadRegistryDisabledLocation(loc, list);
        }

        ReadStartupFolder(Environment.SpecialFolder.Startup, "Startup (РїРѕР»СЊР·РѕРІР°С‚РµР»СЊ)", list);
        ReadStartupFolder(Environment.SpecialFolder.CommonStartup, "Startup (РІСЃРµ РїРѕР»СЊР·РѕРІР°С‚РµР»Рё)", list);
        ReadDisabledStartupFolder(Environment.SpecialFolder.Startup, "Startup (РїРѕР»СЊР·РѕРІР°С‚РµР»СЊ)", list);
        ReadDisabledStartupFolder(Environment.SpecialFolder.CommonStartup, "Startup (РІСЃРµ РїРѕР»СЊР·РѕРІР°С‚РµР»Рё)", list);

        return list
            .OrderByDescending(e => e.Enabled)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void ReadRegistryLocation(RegistryLocation loc, bool enabled, List<StartupEntry> list)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(loc.Hive, loc.View);
            using var key = baseKey.OpenSubKey(loc.SubKey, writable: false);
            if (key is null) return;

            foreach (var name in key.GetValueNames())
            {
                var value = key.GetValue(name)?.ToString() ?? string.Empty;
                var resolved = ResolveCommandPath(value);
                list.Add(new StartupEntry
                {
                    Name = name,
                    Command = value,
                    Source = loc.Label,
                    SourceKind = StartupSourceKind.Registry,
                    SourceLocation = LocationId(loc),
                    Enabled = enabled,
                    ResolvedPath = resolved,
                    FileExists = resolved is not null && File.Exists(resolved)
                });
            }
        }
        catch
        {
        }
    }

    private static void ReadRegistryDisabledLocation(RegistryLocation loc, List<StartupEntry> list)
    {
        try
        {
            var disabledSubKey = DisabledRegistrySubKey(loc);
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default);
            using var key = baseKey.OpenSubKey(disabledSubKey, writable: false);
            if (key is null) return;

            foreach (var name in key.GetValueNames())
            {
                var stored = key.GetValue(name)?.ToString() ?? string.Empty;
                if (!TryParseDisabledValue(stored, out var originalName, out var command))
                    continue;

                var resolved = ResolveCommandPath(command);
                list.Add(new StartupEntry
                {
                    Name = originalName,
                    Command = command,
                    Source = loc.Label + " (РѕС‚РєР».)",
                    SourceKind = StartupSourceKind.Registry,
                    SourceLocation = LocationId(loc),
                    Enabled = false,
                    ResolvedPath = resolved,
                    FileExists = resolved is not null && File.Exists(resolved)
                });
            }
        }
        catch
        {
        }
    }

    private static void ReadStartupFolder(Environment.SpecialFolder folder, string label, List<StartupEntry> list)
    {
        try
        {
            var path = Environment.GetFolderPath(folder);
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;

            foreach (var file in Directory.GetFiles(path))
            {
                var ext = Path.GetExtension(file);
                if (ext.Equals(".disabled", StringComparison.OrdinalIgnoreCase)) continue;
                var name = Path.GetFileNameWithoutExtension(file);
                list.Add(new StartupEntry
                {
                    Name = name,
                    Command = file,
                    Source = label,
                    SourceKind = StartupSourceKind.StartupFolder,
                    SourceLocation = path,
                    FileName = Path.GetFileName(file),
                    Enabled = true,
                    ResolvedPath = file,
                    FileExists = File.Exists(file)
                });
            }
        }
        catch
        {
        }
    }

    private static void ReadDisabledStartupFolder(Environment.SpecialFolder folder, string label, List<StartupEntry> list)
    {
        try
        {
            var path = Environment.GetFolderPath(folder);
            var disabledDir = Path.Combine(path, "Disabled.AutoHelper");
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(disabledDir)) return;

            foreach (var file in Directory.GetFiles(disabledDir))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                list.Add(new StartupEntry
                {
                    Name = name,
                    Command = file,
                    Source = label + " (РѕС‚РєР».)",
                    SourceKind = StartupSourceKind.StartupFolder,
                    SourceLocation = path,
                    FileName = Path.GetFileName(file),
                    Enabled = false,
                    ResolvedPath = file,
                    FileExists = File.Exists(file)
                });
            }
        }
        catch
        {
        }
    }

    public static void Disable(StartupEntry entry)
    {
        if (!entry.Enabled) return;
        if (entry.SourceKind == StartupSourceKind.Registry)
            DisableRegistry(entry);
        else
            DisableFolder(entry);
    }

    public static void Enable(StartupEntry entry)
    {
        if (entry.Enabled) return;
        if (entry.SourceKind == StartupSourceKind.Registry)
            EnableRegistry(entry);
        else
            EnableFolder(entry);
    }

    public static void Delete(StartupEntry entry)
    {
        if (entry.SourceKind == StartupSourceKind.Registry)
            DeleteRegistry(entry);
        else
            DeleteFolder(entry);
    }

    private static void DisableRegistry(StartupEntry entry)
    {
        var loc = ParseLocationId(entry.SourceLocation);
        using var baseKey = RegistryKey.OpenBaseKey(loc.Hive, loc.View);
        using var key = baseKey.OpenSubKey(loc.SubKey, writable: true)
            ?? throw new InvalidOperationException("РќРµ СѓРґР°Р»РѕСЃСЊ РѕС‚РєСЂС‹С‚СЊ РєР»СЋС‡ СЂРµРµСЃС‚СЂР°. Р’РѕР·РјРѕР¶РЅРѕ, РЅСѓР¶РЅС‹ РїСЂР°РІР° Р°РґРјРёРЅРёСЃС‚СЂР°С‚РѕСЂР°.");

        var value = key.GetValue(entry.Name)?.ToString() ?? entry.Command;
        key.DeleteValue(entry.Name, throwOnMissingValue: false);

        var disabledSubKey = DisabledRegistrySubKey(loc);
        using var storeBase = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default);
        using var store = storeBase.CreateSubKey(disabledSubKey, writable: true)
            ?? throw new InvalidOperationException("РќРµ СѓРґР°Р»РѕСЃСЊ СЃРѕС…СЂР°РЅРёС‚СЊ Р·Р°РїРёСЃСЊ РґР»СЏ РІРѕСЃСЃС‚Р°РЅРѕРІР»РµРЅРёСЏ.");
        var storageName = EncodeDisabledName(entry.Name);
        store.SetValue(storageName, entry.Name + "\0" + value);
    }

    private static void EnableRegistry(StartupEntry entry)
    {
        var loc = ParseLocationId(entry.SourceLocation);
        var disabledSubKey = DisabledRegistrySubKey(loc);
        using var storeBase = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default);
        using var store = storeBase.OpenSubKey(disabledSubKey, writable: true)
            ?? throw new InvalidOperationException("РћС‚РєР»СЋС‡С‘РЅРЅР°СЏ Р·Р°РїРёСЃСЊ РЅРµ РЅР°Р№РґРµРЅР°.");

        string? foundValueName = null;
        string command = entry.Command;
        foreach (var vn in store.GetValueNames())
        {
            var stored = store.GetValue(vn)?.ToString() ?? string.Empty;
            if (TryParseDisabledValue(stored, out var originalName, out var cmd) &&
                string.Equals(originalName, entry.Name, StringComparison.Ordinal))
            {
                foundValueName = vn;
                command = cmd;
                break;
            }
        }

        if (foundValueName is null)
            throw new InvalidOperationException("РћС‚РєР»СЋС‡С‘РЅРЅР°СЏ Р·Р°РїРёСЃСЊ РЅРµ РЅР°Р№РґРµРЅР° РІ С…СЂР°РЅРёР»РёС‰Рµ AutoHelper.");

        using var baseKey = RegistryKey.OpenBaseKey(loc.Hive, loc.View);
        using var key = baseKey.OpenSubKey(loc.SubKey, writable: true) ?? baseKey.CreateSubKey(loc.SubKey, writable: true);
        if (key is null) throw new InvalidOperationException("РќРµ СѓРґР°Р»РѕСЃСЊ РѕС‚РєСЂС‹С‚СЊ РєР»СЋС‡ Р°РІС‚РѕР·Р°РіСЂСѓР·РєРё.");
        key.SetValue(entry.Name, command);
        store.DeleteValue(foundValueName, throwOnMissingValue: false);
    }

    private static void DeleteRegistry(StartupEntry entry)
    {
        if (entry.Enabled)
        {
            var loc = ParseLocationId(entry.SourceLocation);
            using var baseKey = RegistryKey.OpenBaseKey(loc.Hive, loc.View);
            using var key = baseKey.OpenSubKey(loc.SubKey, writable: true)
                ?? throw new InvalidOperationException("РќРµ СѓРґР°Р»РѕСЃСЊ РѕС‚РєСЂС‹С‚СЊ РєР»СЋС‡ СЂРµРµСЃС‚СЂР°.");
            key.DeleteValue(entry.Name, throwOnMissingValue: false);
        }
        else
        {
            var loc = ParseLocationId(entry.SourceLocation);
            var disabledSubKey = DisabledRegistrySubKey(loc);
            using var storeBase = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default);
            using var store = storeBase.OpenSubKey(disabledSubKey, writable: true);
            if (store is null) return;
            foreach (var vn in store.GetValueNames())
            {
                var stored = store.GetValue(vn)?.ToString() ?? string.Empty;
                if (TryParseDisabledValue(stored, out var originalName, out _) &&
                    string.Equals(originalName, entry.Name, StringComparison.Ordinal))
                {
                    store.DeleteValue(vn, throwOnMissingValue: false);
                    break;
                }
            }
        }
    }

    private static void DisableFolder(StartupEntry entry)
    {
        var sourcePath = entry.Command;
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("Р¤Р°Р№Р» Р°РІС‚РѕР·Р°РіСЂСѓР·РєРё РЅРµ РЅР°Р№РґРµРЅ.", sourcePath);
        var disabledDir = Path.Combine(entry.SourceLocation, "Disabled.AutoHelper");
        Directory.CreateDirectory(disabledDir);
        var dest = Path.Combine(disabledDir, Path.GetFileName(sourcePath));
        dest = EnsureUniquePath(dest);
        File.Move(sourcePath, dest);
    }

    private static void EnableFolder(StartupEntry entry)
    {
        var sourcePath = entry.Command;
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("Р¤Р°Р№Р» РѕС‚РєР»СЋС‡С‘РЅРЅРѕР№ Р·Р°РїРёСЃРё РЅРµ РЅР°Р№РґРµРЅ.", sourcePath);
        var dest = Path.Combine(entry.SourceLocation, Path.GetFileName(sourcePath));
        dest = EnsureUniquePath(dest);
        File.Move(sourcePath, dest);
    }

    private static void DeleteFolder(StartupEntry entry)
    {
        var path = entry.Command;
        if (File.Exists(path)) File.Delete(path);
    }

    public static void OpenFileLocation(StartupEntry entry)
    {
        var path = entry.ResolvedPath;
        if (string.IsNullOrWhiteSpace(path)) return;

        if (File.Exists(path))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{path}\"",
                UseShellExecute = true
            });
            return;
        }

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
        }
    }

    private static string LocationId(RegistryLocation loc)
    {
        var hive = loc.Hive switch
        {
            RegistryHive.CurrentUser => "HKCU",
            RegistryHive.LocalMachine => "HKLM",
            _ => loc.Hive.ToString()
        };
        var view = loc.View == RegistryView.Registry32 ? "32" : loc.View == RegistryView.Registry64 ? "64" : "Default";
        return $"{hive}|{view}|{loc.SubKey}";
    }

    private static RegistryLocation ParseLocationId(string id)
    {
        var parts = id.Split('|', 3);
        if (parts.Length != 3) throw new InvalidOperationException("РќРµРєРѕСЂСЂРµРєС‚РЅС‹Р№ РёСЃС‚РѕС‡РЅРёРє Р·Р°РїРёСЃРё.");
        var hive = parts[0] switch
        {
            "HKCU" => RegistryHive.CurrentUser,
            "HKLM" => RegistryHive.LocalMachine,
            _ => throw new InvalidOperationException("РќРµРёР·РІРµСЃС‚РЅС‹Р№ hive.")
        };
        var view = parts[1] switch
        {
            "32" => RegistryView.Registry32,
            "64" => RegistryView.Registry64,
            _ => RegistryView.Default
        };
        return new RegistryLocation(hive, view, parts[2], parts[2]);
    }

    private static string DisabledRegistrySubKey(RegistryLocation loc)
    {
        var hive = loc.Hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM";
        var view = loc.View == RegistryView.Registry32 ? "32" : loc.View == RegistryView.Registry64 ? "64" : "D";
        var safe = loc.SubKey.Replace('\\', '_');
        return $"{AppStorageRoot}\\{hive}_{view}_{safe}";
    }

    private static string EncodeDisabledName(string name) => Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(name));

    private static bool TryParseDisabledValue(string stored, out string originalName, out string command)
    {
        var idx = stored.IndexOf('\0');
        if (idx < 0)
        {
            originalName = string.Empty;
            command = stored;
            return false;
        }
        originalName = stored[..idx];
        command = stored[(idx + 1)..];
        return true;
    }

    private static string EnsureUniquePath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path) ?? ".";
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int i = 1; i < 1000; i++)
        {
            var candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
        }
        return Path.Combine(dir, $"{name} ({Guid.NewGuid():N}){ext}");
    }

    private static string? ResolveCommandPath(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        var cmd = command.Trim();

        if (cmd.StartsWith('"'))
        {
            var end = cmd.IndexOf('"', 1);
            if (end > 1) return Environment.ExpandEnvironmentVariables(cmd[1..end]);
        }

        var expanded = Environment.ExpandEnvironmentVariables(cmd);
        if (File.Exists(expanded)) return expanded;

        var match = Regex.Match(expanded, @"^([A-Za-z]:\\[^""]+?\.(?:exe|cmd|bat|com|vbs|js|lnk|ps1))(\s|$)", RegexOptions.IgnoreCase);
        if (match.Success) return match.Groups[1].Value;

        var space = expanded.IndexOf(' ');
        if (space > 0)
        {
            var candidate = expanded[..space];
            if (candidate.Contains('\\') || candidate.Contains('/')) return candidate;
        }

        return expanded.Contains('\\') ? expanded : null;
    }
}
