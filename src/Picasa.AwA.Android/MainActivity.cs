using Android.App;
using Android.Content.PM;
using Android.OS;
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
    LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.Orientation
        | ConfigChanges.ScreenSize
        | ConfigChanges.KeyboardHidden
        | ConfigChanges.SmallestScreenSize
        | ConfigChanges.ScreenLayout
        | ConfigChanges.UiMode
        | ConfigChanges.FontScale)]
public sealed class MainActivity : AwAUIActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        // Swiping back on the root screen minimizes the task instead of finishing/destroying the Activity;
        // repeatedly reopening then resumes the same UI instead of recreating EGL/Activity resources.
        AndroidHostBridge.MinimizeRequested = () => MoveTaskToBack(true);
        base.OnCreate(savedInstanceState);
    }

    protected override void OnDestroy()
    {
        if (AndroidHostBridge.MinimizeRequested is not null) AndroidHostBridge.MinimizeRequested = null;
        base.OnDestroy();
    }

    protected override Application CreateApplication(AppHostContext context) => new PicasaApplication();

    protected override void Configure(AndroidAppBuilder builder) =>
        builder
            .UseRenderCacheOptions(AppRenderTuning.CreateCacheOptions())
#if DEBUG
            .UseDevToolsPanel()
            .UseRemoteDevTools()
#endif
            .ConfigurePlatform(platform => platform.GetService<ISystemBarsService>()?.SetStatusBarStyle(SystemBarStyle.Default));
}
