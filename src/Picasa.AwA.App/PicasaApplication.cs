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

    public override void Initialize()
    {
        ArcControls.Register();
        ArcTheme.Register();
        AppTheme.Use("arc");
        CodecBootstrapper.RegisterBuiltins(enableHeif: true);
    }

    protected override Node? CreateMainView() => new PicasaShell();

    protected override void ConfigureMainWindow(WindowOptions options)
    {
        options.Title = "Picasa.AwA";
        options.Size = new Size(1440, 900);
    }
}
