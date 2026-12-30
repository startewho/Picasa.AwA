using AwA.Arc;
using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using Picasa.AwA.Imaging;

namespace Picasa.AwA.App;

public sealed class PicasaApplication : Application
{
    /// <summary>Optional file/folder path passed by a desktop host before the app starts.</summary>
    public static string? StartupArgument { get; set; }

    /// <summary>Headless preview/test hook: after a folder loads, open this index in the viewer once (-1 disables).</summary>
    public static int AutoOpenIndex { get; set; } = -1;

    /// <summary>Headless preview/test hook: open the info panel when entering the viewer.</summary>
    public static bool AutoOpenInfo { get; set; }

    /// <summary>Headless preview/smoke hook: start QR extraction once after the shell mounts.</summary>
    public static bool AutoExtractQr { get; set; }

    /// <summary>Headless preview/test hook: force light/dark theme at startup (null = use persisted preference).</summary>
    public static bool? ForceLightTheme { get; set; }

    /// <summary>CI smoke hook: when set, the desktop shell closes its window after the given delay.</summary>
    public static int? SmokeTestExitDelayMs { get; set; }

    /// <summary>Smoke probe: open the standalone settings window once after startup.</summary>
    public static bool SmokeTestOpenSettings { get; set; }

    private PicasaShell? _shell;

    public override void Initialize()
    {
        ArcControls.Register();
        ArcTheme.Register();
        AppTheme.Use("arc");
        CodecBootstrapper.RegisterBuiltins(enableHeif: true);
    }

    protected override Node? CreateMainView()
    {
        _shell = new PicasaShell();
        return _shell;
    }

    protected override void ConfigureMainWindow(WindowOptions options)
    {
        options.Title = "Picasa.AwA";
        options.Size = new Size(1440, 900);
        options.MinWidth = 360;
        options.MinHeight = 480;
        // Hide the native title bar and draw our own caption area inside the client area, while keeping
        // native Win11 rounded corners, shadow, snap layouts, system menu and edge resizing.
        options.Decorations = WindowDecorations.ExtendClientArea;
        options.CornerPreference = WindowCornerPreference.Round;
        bool light = _shell?.Store.IsLightTheme.Peek() ?? ForceLightTheme ?? false;
        options.Theme = light ? WindowTheme.Light : WindowTheme.Dark;
        options.Icon = AppIcon.CreateWindowBitmap(256);
    }
}
