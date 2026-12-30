using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Picasa.AwA.Core;

/// <summary>
/// Case-insensitive natural filename comparison matching Windows Explorer's default logical order:
/// consecutive digits compare by numeric value (photo2 precedes photo10), while equal numbers keep
/// longer leading-zero runs first (photo001 precedes photo01 precedes photo1). On Windows this calls
/// the same <c>StrCmpLogicalW</c> routine Explorer uses; other platforms use the managed natural
/// fallback below so Android and browser WASM stay consistent without native dependencies.
/// </summary>
public sealed class NaturalFileNameComparer : IComparer<string?>
{
    public static NaturalFileNameComparer Instance { get; } = new();

    private NaturalFileNameComparer() { }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int StrCmpLogicalW(string x, string y);

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;
        if (OperatingSystem.IsWindows())
        {
            try { return StrCmpLogicalW(x, y); }
            catch { /* fall through to the managed fallback */ }
        }
        return CompareManaged(x, y);
    }

    private static int CompareManaged(string x, string y)
    {
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            char a = x[i], b = y[j];
            bool digitA = IsAsciiDigit(a), digitB = IsAsciiDigit(b);
            if (digitA && digitB)
            {
                int startX = i, startY = j;
                while (i < x.Length && IsAsciiDigit(x[i])) i++;
                while (j < y.Length && IsAsciiDigit(y[j])) j++;

                int significantX = startX;
                while (significantX < i - 1 && x[significantX] == '0') significantX++;
                int significantY = startY;
                while (significantY < j - 1 && y[significantY] == '0') significantY++;

                int digitsX = i - significantX, digitsY = j - significantY;
                if (digitsX != digitsY) return digitsX < digitsY ? -1 : 1;
                for (int k = 0; k < digitsX; k++)
                {
                    char dx = x[significantX + k], dy = y[significantY + k];
                    if (dx != dy) return dx < dy ? -1 : 1;
                }

                int runX = i - startX, runY = j - startY;
                if (runX != runY) return runX > runY ? -1 : 1;
                continue;
            }
            if (digitA != digitB) return digitA ? -1 : 1;

            char upperA = char.ToUpperInvariant(a), upperB = char.ToUpperInvariant(b);
            if (upperA != upperB) return upperA < upperB ? -1 : 1;
            i++;
            j++;
        }
        if (i < x.Length) return 1;
        if (j < y.Length) return -1;
        return 0;
    }

    private static bool IsAsciiDigit(char c) => (uint)(c - '0') <= 9;
}
