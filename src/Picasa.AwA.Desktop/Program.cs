using AwAUI.Desktop;
using Picasa.AwA.App;

namespace Picasa.AwA.Desktop;

public static class Program
{
    public static int Main(string[] args) =>
        AwAppBuilder.Create()
#if DEBUG
            .UseDevToolsPanel()
#endif
            .RunApplication(new PicasaApplication(), args);
}
