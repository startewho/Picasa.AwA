using System;

namespace Picasa.AwA.App;

/// <summary>
/// Optional host hooks registered by the Android head. Kept platform-neutral so shared navigation/back handling
/// can minimize the task on Android without referencing Android APIs from the shared App assembly.
/// </summary>
public static class AndroidHostBridge
{
    /// <summary>Move the current Android task to the background (minimize). Returns true when handled.</summary>
    public static Func<bool>? MinimizeRequested { get; set; }
}
