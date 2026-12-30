using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using AwAUI.Localization;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

/// <summary>
/// Launches configured external image editors / viewers. Kept platform-neutral in the shared App assembly:
/// Windows/Linux/macOS use <see cref="Process"/>; mobile and browser return a friendly error.
/// </summary>
public static class ExternalAppBridge
{
    /// <summary>Test/headless hook: replaces the actual process launch. Returns an error message or null.</summary>
    internal static Func<ExternalApp, string, string?>? LaunchOverride { get; set; }

    public static string? Launch(ExternalApp app, string filePath, LocalizationManager? localization = null)
    {
        if (LaunchOverride is not null) return LaunchOverride(app, filePath);
        return LaunchProcess(app, filePath, localization);
    }

    internal static string BuildArguments(ExternalApp app, string filePath) =>
        BuildArguments(Environment.ExpandEnvironmentVariables(app.Arguments ?? ""), filePath);

    /// <summary>
    /// Replaces <c>{file}</c> in the configured template with a quoted image path. When the template has no
    /// placeholder the quoted path is appended; when the placeholder is wrapped in quotes the wrapper is removed
    /// so the path is never double-quoted.
    /// </summary>
    internal static string BuildArguments(string template, string filePath)
    {
        string quotedPath = "\"" + filePath + "\"";
        if (string.IsNullOrWhiteSpace(template)) return quotedPath;
        const string token = "{file}";
        if (template.IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0)
            return template.TrimEnd() + " " + quotedPath;

        var sb = new StringBuilder(template.Length + filePath.Length + 8);
        int i = 0;
        while (i < template.Length)
        {
            int idx = template.IndexOf(token, i, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                sb.Append(template, i, template.Length - i);
                break;
            }
            bool wrapped = idx > 0 && template[idx - 1] == '"'
                && idx + token.Length < template.Length && template[idx + token.Length] == '"';
            if (wrapped)
            {
                sb.Append(template, i, idx - 1 - i);
                sb.Append(quotedPath);
                i = idx + token.Length + 1;
            }
            else
            {
                sb.Append(template, i, idx - i);
                sb.Append(quotedPath);
                i = idx + token.Length;
            }
        }
        return sb.ToString().Trim();
    }

    internal static string T(LocalizationManager? localization, string key, params object?[] args) =>
        localization?.T(key, args) ?? key;

    private static string? LaunchProcess(ExternalApp app, string filePath, LocalizationManager? localization)
    {
        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() || OperatingSystem.IsBrowser())
            return T(localization, "external.unsupported");
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return T(localization, "external.fileMissing");
        string executable = Environment.ExpandEnvironmentVariables(app.ExecutablePath ?? "").Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(executable))
            return T(localization, "external.pathEmpty");
        if ((Path.IsPathRooted(executable) || executable.Contains('/') || executable.Contains('\\')) && !File.Exists(executable))
            return T(localization, "external.notFound", executable);
        try
        {
            var info = new ProcessStartInfo
            {
                FileName = executable,
                Arguments = BuildArguments(app, filePath),
                UseShellExecute = true,
            };
            if (Path.IsPathRooted(executable))
            {
                string? dir = Path.GetDirectoryName(executable);
                if (!string.IsNullOrEmpty(dir)) info.WorkingDirectory = dir;
            }
            using var process = Process.Start(info);
            return null;
        }
        catch (Exception ex)
        {
            return T(localization, "external.launchFailed", app.Name, ex.Message);
        }
    }
}

/// <summary>
/// Windows per-user file association registration. Other desktop platforms degrade gracefully; tests replace
/// <see cref="QueryOverride"/> / <see cref="SetOverride"/> / <see cref="OpenDefaultAppsOverride"/>.
/// </summary>
public static class FileAssociationBridge
{
    internal static Func<IReadOnlyList<string>>? QueryOverride { get; set; }
    internal static Func<string, bool, string?>? SetOverride { get; set; }
    internal static Action? OpenDefaultAppsOverride { get; set; }
    internal static bool? SupportedOverride { get; set; }

    public static bool IsSupported => SupportedOverride ?? OperatingSystem.IsWindows();

    public static IReadOnlyList<string> GetAssociated()
    {
        if (QueryOverride is not null) return QueryOverride();
        if (!IsSupported) return Array.Empty<string>();
        try { return WindowsFileAssociations.GetAssociated(); }
        catch { return Array.Empty<string>(); }
    }

    public static string? SetAssociated(string extension, bool associate, LocalizationManager? localization = null)
    {
        try
        {
            if (SetOverride is not null) return SetOverride(extension, associate);
            if (!IsSupported) return ExternalAppBridge.T(localization, "assoc.windowsOnlyBridge");
            WindowsFileAssociations.SetAssociated(extension, associate, localization);
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    public static string? OpenDefaultApps(LocalizationManager? localization = null)
    {
        try
        {
            if (OpenDefaultAppsOverride is not null) { OpenDefaultAppsOverride(); return null; }
            if (!IsSupported) return ExternalAppBridge.T(localization, "assoc.windowsOnlyBridge");
            WindowsFileAssociations.OpenDefaultApps();
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }
}

/// <summary>Win32 registry / Shell notifications for per-user file associations (HKCU only, no admin rights).</summary>
internal static class WindowsFileAssociations
{
    private const string ProgId = "PicasaAwA.Image";
    private const string AppKey = @"Software\Picasa.AwA";
    private const string CapabilitiesKey = AppKey + @"\Capabilities";
    private const string ProgIdKey = @"Software\Classes\" + ProgId;

    private static readonly IntPtr HKeyCurrentUser = new(unchecked((int)0x80000001));
    private const int KeyAllAccess = 0xF003F;
    private const int KeyRead = 0x20019;
    private const int RegSz = 1;
    private const int ErrorFileNotFound = 2;
    private const int ErrorMoreData = 234;
    private const int ShcneAssocChanged = 0x08000000;

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegCreateKeyExW(
        IntPtr hKey, string lpSubKey, int reserved, string? lpClass, int options, int samDesired,
        IntPtr lpSecurityAttributes, out IntPtr phkResult, out int lpdwDisposition);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegOpenKeyExW(IntPtr hKey, string lpSubKey, int ulOptions, int samDesired, out IntPtr phkResult);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegSetValueExW(IntPtr hKey, string? lpValueName, int reserved, int dwType, byte[] lpData, int cbData);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegQueryValueExW(IntPtr hKey, string? lpValueName, IntPtr lpReserved, out int lpType, byte[]? lpData, ref int lpcbData);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegDeleteValueW(IntPtr hKey, string? lpValueName);

    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern int RegCloseKey(IntPtr hKey);

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    public static string ExecutablePath(LocalizationManager? localization = null)
    {
        string? path = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(path))
            path = Process.GetCurrentProcess().MainModule?.FileName;
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException(ExternalAppBridge.T(localization, "assoc.noExecutablePath"));
        return path!;
    }

    public static void SetAssociated(string extension, bool associate, LocalizationManager? localization = null)
    {
        string ext = extension.Trim().TrimStart('.').ToLowerInvariant();
        if (!FormatCatalog.IsKnownExtension(ext))
            throw new ArgumentException(ExternalAppBridge.T(localization, "assoc.unsupportedExtension", extension));
        if (associate) Associate(ext, localization);
        else Unassociate(ext, localization);
        SHChangeNotify(ShcneAssocChanged, 0, IntPtr.Zero, IntPtr.Zero);
    }

    private static void Associate(string ext, LocalizationManager? localization)
    {
        string exe = ExecutablePath(localization);
        string quotedExe = "\"" + exe + "\"";
        string dot = "." + ext;
        SetString(ProgIdKey, null, ExternalAppBridge.T(localization, "assoc.progIdDescription"), localization);
        SetString(ProgIdKey + @"\DefaultIcon", null, quotedExe + ",0", localization);
        SetString(ProgIdKey + @"\shell\open\command", null, quotedExe + " \"%1\"", localization);
        SetString(@"Software\Classes\" + dot, null, ProgId, localization);
        SetString(@"Software\Classes\" + dot + @"\OpenWithProgids", ProgId, "", localization);
        // Explorer also reads the per-extension OpenWithProgids list under FileExts.
        SetString(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + dot + @"\OpenWithProgids", ProgId, "", localization);
        SetString(AppKey, "InstallPath", Path.GetDirectoryName(exe) ?? "", localization);
        SetString(CapabilitiesKey, "ApplicationName", "Picasa.AwA", localization);
        SetString(CapabilitiesKey, "ApplicationDescription", ExternalAppBridge.T(localization, "assoc.appDescription"), localization);
        SetString(CapabilitiesKey, "ApplicationIcon", quotedExe + ",0", localization);
        SetString(CapabilitiesKey + @"\FileAssociations", dot, ProgId, localization);
        SetString(@"Software\RegisteredApplications", "Picasa.AwA", CapabilitiesKey, localization);
    }

    private static void Unassociate(string ext, LocalizationManager? localization)
    {
        string dot = "." + ext;
        string extKey = @"Software\Classes\" + dot;
        if (string.Equals(GetString(extKey, null, localization), ProgId, StringComparison.OrdinalIgnoreCase))
            DeleteValue(extKey, null, localization);
        DeleteValue(extKey + @"\OpenWithProgids", ProgId, localization);
        DeleteValue(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + dot + @"\OpenWithProgids", ProgId, localization);
        DeleteValue(CapabilitiesKey + @"\FileAssociations", dot, localization);
    }

    public static IReadOnlyList<string> GetAssociated()
    {
        var list = new List<string>();
        foreach (var raw in FormatCatalog.AllExtensions)
        {
            string ext = raw.Trim().TrimStart('.').ToLowerInvariant();
            if (ext.Length == 0) continue;
            try
            {
                if (string.Equals(GetString(@"Software\Classes\." + ext, null, null), ProgId, StringComparison.OrdinalIgnoreCase))
                    list.Add(ext);
            }
            catch { }
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    public static void OpenDefaultApps()
    {
        var info = new ProcessStartInfo
        {
            FileName = "ms-settings:defaultapps",
            UseShellExecute = true,
        };
        using var process = Process.Start(info);
    }

    public static void SetString(string subKey, string? valueName, string value, LocalizationManager? localization = null)
    {
        byte[] data = Encoding.Unicode.GetBytes(value + "\0");
        SetRaw(subKey, valueName, RegSz, data, localization);
    }

    private static void SetRaw(string subKey, string? valueName, int valueType, byte[] data, LocalizationManager? localization)
    {
        IntPtr hKey = CreateKeyPath(subKey, localization);
        try
        {
            int result = RegSetValueExW(hKey, valueName, 0, valueType, data, data.Length);
            if (result != 0) throw new IOException(ExternalAppBridge.T(localization, "assoc.registryWriteFailed", result));
        }
        finally
        {
            RegCloseKey(hKey);
        }
    }

    private static void DeleteValue(string subKey, string? valueName, LocalizationManager? localization)
    {
        int open = RegOpenKeyExW(HKeyCurrentUser, subKey, 0, KeyAllAccess, out IntPtr hKey);
        if (open == ErrorFileNotFound) return;
        if (open != 0) throw new IOException(ExternalAppBridge.T(localization, "assoc.registryOpenFailed", open));
        try
        {
            int result = RegDeleteValueW(hKey, valueName);
            if (result != 0 && result != ErrorFileNotFound)
                throw new IOException(ExternalAppBridge.T(localization, "assoc.registryDeleteFailed", result));
        }
        finally
        {
            RegCloseKey(hKey);
        }
    }

    private static string? GetString(string subKey, string? valueName, LocalizationManager? localization)
    {
        int open = RegOpenKeyExW(HKeyCurrentUser, subKey, 0, KeyRead, out IntPtr hKey);
        if (open == ErrorFileNotFound) return null;
        if (open != 0) throw new IOException(ExternalAppBridge.T(localization, "assoc.registryOpenFailed", open));
        try
        {
            int size = 0;
            int result = RegQueryValueExW(hKey, valueName, IntPtr.Zero, out _, null, ref size);
            if (result == ErrorFileNotFound) return null;
            if (result != 0 && result != ErrorMoreData)
                throw new IOException(ExternalAppBridge.T(localization, "assoc.registryReadFailed", result));
            if (size <= 0) return "";
            byte[] data = new byte[size];
            result = RegQueryValueExW(hKey, valueName, IntPtr.Zero, out _, data, ref size);
            if (result != 0) throw new IOException(ExternalAppBridge.T(localization, "assoc.registryReadFailed", result));
            string value = Encoding.Unicode.GetString(data, 0, Math.Min(size, data.Length));
            int nul = value.IndexOf('\0');
            if (nul >= 0) value = value[..nul];
            return value;
        }
        finally
        {
            RegCloseKey(hKey);
        }
    }

    private static IntPtr CreateKeyPath(string path, LocalizationManager? localization)
    {
        string[] parts = path.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        IntPtr current = HKeyCurrentUser;
        bool owned = false;
        try
        {
            foreach (string part in parts)
            {
                int result = RegCreateKeyExW(current, part, 0, null, 0, KeyAllAccess, IntPtr.Zero, out IntPtr next, out _);
                if (result != 0) throw new IOException(ExternalAppBridge.T(localization, "assoc.registryCreateFailed", result));
                if (owned) RegCloseKey(current);
                current = next;
                owned = true;
            }
            if (!owned) throw new IOException(ExternalAppBridge.T(localization, "assoc.registryPathEmpty"));
            return current;
        }
        catch
        {
            if (owned) RegCloseKey(current);
            throw;
        }
    }
}
