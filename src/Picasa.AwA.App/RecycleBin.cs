using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using AwAUI.Localization;

namespace Picasa.AwA.App;

/// <summary>
/// Best-effort "move to recycle bin" for real local files. Non-desktop targets never delete source files;
/// AppStore degrades to removing the item from the current in-memory list instead.
/// </summary>
internal static class RecycleBin
{
    public static bool IsDesktopFileSystem =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsLinux();

    internal static string T(LocalizationManager? localization, string key, params object?[] args) =>
        localization?.T(key, args) ?? key;

    public static bool TryMoveToRecycleBin(string path, out string? error, LocalizationManager? localization = null)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(path)) { error = T(localization, "recycle.noPath"); return false; }
        try
        {
            if (!File.Exists(path)) { error = T(localization, "recycle.fileMissing"); return false; }
            if (OperatingSystem.IsWindows()) return MoveWindows(path, out error, localization);
            if (OperatingSystem.IsMacOS()) return MoveMac(path, out error, localization);
            if (OperatingSystem.IsLinux()) return MoveLinux(path, out error, localization);
            error = T(localization, "recycle.unsupported");
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            error = ex.Message;
            return false;
        }
    }

    // ------------------------------------------------------------------ Windows: SHFileOperationW(FOF_ALLOWUNDO)

    [StructLayout(LayoutKind.Sequential)]
    private struct SHFILEOPSTRUCTW
    {
        public IntPtr hwnd;
        public uint wFunc;
        public IntPtr pFrom;
        public IntPtr pTo;
        public ushort fFlags;
        public int fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public IntPtr lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHFileOperationW(ref SHFILEOPSTRUCTW lpFileOp);

    private static bool MoveWindows(string path, out string? error, LocalizationManager? localization)
    {
        error = null;
        const uint FO_DELETE = 3;
        const ushort FOF_SILENT = 0x0004;
        const ushort FOF_NOCONFIRMATION = 0x0010;
        const ushort FOF_ALLOWUNDO = 0x0040;
        const ushort FOF_NOERRORUI = 0x0400;

        string full = Path.GetFullPath(path);
        // pFrom is a double-NUL-terminated list of paths.
        int chars = full.Length + 2;
        IntPtr buffer = Marshal.AllocHGlobal(chars * 2);
        try
        {
            var data = new char[chars];
            full.CopyTo(0, data, 0, full.Length);
            data[full.Length] = '\0';
            data[full.Length + 1] = '\0';
            Marshal.Copy(data, 0, buffer, chars);

            var op = new SHFILEOPSTRUCTW
            {
                hwnd = IntPtr.Zero,
                wFunc = FO_DELETE,
                pFrom = buffer,
                pTo = IntPtr.Zero,
                fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI),
                fAnyOperationsAborted = 0,
                hNameMappings = IntPtr.Zero,
                lpszProgressTitle = IntPtr.Zero,
            };
            int result = SHFileOperationW(ref op);
            if (result == 0 && op.fAnyOperationsAborted == 0 && !File.Exists(full)) return true;
            error = result != 0
                ? T(localization, "recycle.operationFailed", result.ToString(CultureInfo.InvariantCulture))
                : T(localization, "recycle.cancelled");
            return false;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    // ------------------------------------------------------------------ macOS: ~/.Trash

    private static bool MoveMac(string path, out string? error, LocalizationManager? localization)
    {
        error = null;
        string? home = Environment.GetEnvironmentVariable("HOME");
        if (string.IsNullOrWhiteSpace(home)) home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(home)) { error = T(localization, "recycle.noHome"); return false; }
        string trash = Path.Combine(home, ".Trash");
        try { Directory.CreateDirectory(trash); }
        catch (Exception ex) { error = ex.Message; return false; }
        if (!TryMoveUnique(path, trash, out error, localization)) return false;
        return true;
    }

    // ------------------------------------------------------------------ Linux: XDG trash spec

    private static bool MoveLinux(string path, out string? error, LocalizationManager? localization)
    {
        error = null;
        string? home = Environment.GetEnvironmentVariable("HOME");
        if (string.IsNullOrWhiteSpace(home)) home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(home)) { error = T(localization, "recycle.noHome"); return false; }
        string? xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        string dataHome = !string.IsNullOrWhiteSpace(xdg) ? xdg! : Path.Combine(home, ".local", "share");
        string trash = Path.Combine(dataHome, "Trash");
        string filesDir = Path.Combine(trash, "files");
        string infoDir = Path.Combine(trash, "info");
        try
        {
            Directory.CreateDirectory(filesDir);
            Directory.CreateDirectory(infoDir);
        }
        catch (Exception ex) { error = ex.Message; return false; }

        string full = Path.GetFullPath(path);
        string name = Path.GetFileName(full);
        if (string.IsNullOrEmpty(name)) { error = T(localization, "recycle.invalidName"); return false; }

        for (int n = 0; n < 1000; n++)
        {
            string candidate = n == 0 ? name : name + "." + n.ToString(CultureInfo.InvariantCulture);
            string dest = Path.Combine(filesDir, candidate);
            string info = Path.Combine(infoDir, candidate + ".trashinfo");
            if (File.Exists(dest) || File.Exists(info)) continue;
            try
            {
                string deletionDate = DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
                string encodedPath = EncodeTrashPath(full);
                File.WriteAllText(info, "[Trash Info]\nPath=" + encodedPath + "\nDeletionDate=" + deletionDate + "\n", new UTF8Encoding(false));
                try
                {
                    File.Move(full, dest);
                }
                catch (IOException)
                {
                    // Cross-filesystem move: copy into trash first, then remove the original.
                    File.Copy(full, dest, overwrite: false);
                    File.Delete(full);
                }
                return true;
            }
            catch (IOException ex)
            {
                TryDelete(info);
                if (File.Exists(dest)) continue;
                error = ex.Message;
                return false;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or NotSupportedException)
            {
                TryDelete(info);
                error = ex.Message;
                return false;
            }
        }
        error = T(localization, "recycle.tooManyDuplicates");
        return false;
    }

    private static string EncodeTrashPath(string fullPath)
    {
        string normalized = fullPath.Replace('\\', '/');
        var parts = normalized.Split('/');
        for (int i = 0; i < parts.Length; i++) parts[i] = Uri.EscapeDataString(parts[i]);
        return string.Join("/", parts);
    }

    private static bool TryMoveUnique(string path, string directory, out string? error, LocalizationManager? localization)
    {
        error = null;
        string name = Path.GetFileName(path);
        for (int n = 0; n < 1000; n++)
        {
            string candidate = n == 0 ? name : name + "." + n.ToString(CultureInfo.InvariantCulture);
            string dest = Path.Combine(directory, candidate);
            if (File.Exists(dest) || Directory.Exists(dest)) continue;
            try
            {
                File.Move(path, dest);
                return true;
            }
            catch (IOException)
            {
                if (File.Exists(dest)) continue;
                throw;
            }
        }
        error = T(localization, "recycle.tooManyDuplicates");
        return false;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
