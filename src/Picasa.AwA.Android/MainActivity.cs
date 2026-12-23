using Android.App;
using Android.Content.PM;
using AwAUI;
using AwAUI.Android;
using AwAUI.Platform;
using Picasa.AwA.App;
using Application = AwAUI.UI.Application;

namespace Picasa.AwA.Android;

[Activity(
    Label = "Picasa.AwA",
    MainLauncher = true,
    Exported = true,
    ConfigurationChanges = ConfigChanges.Orientation
        | ConfigChanges.ScreenSize
        | ConfigChanges.KeyboardHidden
        | ConfigChanges.SmallestScreenSize
        | ConfigChanges.ScreenLayout
        | ConfigChanges.UiMode
        | ConfigChanges.FontScale)]
public sealed class MainActivity : AwAUIActivity
{
    protected override Application CreateApplication(AppHostContext context) => new PicasaApplication();

    protected override void Configure(AndroidAppBuilder builder) =>
        builder
#if DEBUG
            .UseDevToolsPanel()
            .UseRemoteDevTools()
#endif
            .ConfigurePlatform(platform => platform.GetService<ISystemBarsService>()?.SetStatusBarStyle(SystemBarStyle.Default));
}
