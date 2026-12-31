using System;
using System.IO;
using AwAUI.Desktop;
using Picasa.AwA.App;

namespace Picasa.AwA.Desktop;

public static class Program
{
    // AwAUI's Win32 drop target and native file dialogs require OLE/COM in an STA apartment.
    [STAThread]
    public static int Main(string[] args)
    {
        foreach (var arg in args)
        {
            if (string.IsNullOrWhiteSpace(arg) || arg.StartsWith("--", System.StringComparison.Ordinal)) continue;
            if (File.Exists(arg) || Directory.Exists(arg))
            {
                PicasaApplication.StartupArgument = Path.GetFullPath(arg);
                break;
            }
        }
        if (Array.IndexOf(args, "--smoke-test") >= 0)
            PicasaApplication.SmokeTestExitDelayMs = 1200;
        if (Array.IndexOf(args, "--smoke-settings") >= 0)
            PicasaApplication.SmokeTestOpenSettings = true;
        if (Array.IndexOf(args, "--smoke-qr") >= 0)
        {
            PicasaApplication.AutoExtractQr = true;
            PicasaApplication.SmokeTestExitDelayMs = Math.Max(PicasaApplication.SmokeTestExitDelayMs ?? 0, 2600);
        }

        return AwAppBuilder.Create()
            .UseRenderCacheOptions(AppRenderTuning.CreateCacheOptions())
            // Linux (especially GNOME/Wayland without a decoration protocol) uses our custom caption bar as CSD.
            .UseClientSideWindowDecorations()
#if DEBUG
            .UseDevToolsPanel()
#endif
            .RunApplication(new PicasaApplication(), args);
    }
}
