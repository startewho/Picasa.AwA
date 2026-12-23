using AwA.Arc;
using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using Picasa.AwA.Imaging;

namespace Picasa.AwA.App;

public sealed class PicasaApplication : Application
{
    public override void Initialize()
    {
        ArcControls.Register();
        ArcTheme.Register();
        AppTheme.Use("arc");
        CodecBootstrapper.RegisterBuiltins(enableHeif: true);
    }

    protected override Node? CreateMainView() => new Text("Picasa.AwA");

    protected override void ConfigureMainWindow(WindowOptions options)
    {
        options.Title = "Picasa.AwA";
        options.Size = new Size(1440, 900);
    }
}
