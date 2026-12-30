using System;
using System.Collections.Generic;

namespace Picasa.AwA.App;

/// <summary>
/// Minimal, reflection-free INI reader (sections, key=value, ;/# comments). NativeAOT-safe by construction.
/// </summary>
internal sealed class IniConfig
{
    private readonly record struct Entry(string Section, string Key, string Value);

    private readonly List<Entry> _entries = new();

    public static IniConfig Parse(IEnumerable<string> lines)
    {
        var config = new IniConfig();
        string section = "";
        foreach (string rawLine in lines)
        {
            string line = rawLine.TrimStart('\uFEFF').Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            if (line[0] == '[')
            {
                int end = line.IndexOf(']');
                if (end > 1) section = line[1..end].Trim();
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line[..eq].Trim();
            string value = line[(eq + 1)..].Trim();
            if (key.Length > 0)
                config._entries.Add(new Entry(section, key, value));
        }
        return config;
    }

    public string? Get(string section, string key)
    {
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            var entry = _entries[i];
            if (string.Equals(entry.Section, section, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase))
                return entry.Value;
        }
        return null;
    }

    public IEnumerable<string> GetValues(string section)
    {
        foreach (var entry in _entries)
        {
            if (string.Equals(entry.Section, section, StringComparison.OrdinalIgnoreCase))
                yield return entry.Value;
        }
    }
}
