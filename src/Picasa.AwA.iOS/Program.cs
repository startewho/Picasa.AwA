using AwAUI.iOS;
using AwAUI.Platform;
using Picasa.AwA.App;

namespace Picasa.AwA.iOS;

public static class Program
{
    public static void Main(string[] args) =>
        IosAppBuilder.Create()
#if DEBUG
            .UseDevToolsPanel()
            .UseRemoteDevTools()
#endif
            .ConfigurePlatform(platform => platform.GetService<ISystemBarsService>()?.SetStatusBarStyle(SystemBarStyle.Default))
            .RunApplication(_ => new PicasaApplication(), args);
}
