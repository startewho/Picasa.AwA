using System;
using System.IO;
using AwAUI.Desktop;
using Picasa.AwA.App;

namespace Picasa.AwA.Desktop;

public static class Program
{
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

        return AwAppBuilder.Create()
#if DEBUG
            .UseDevToolsPanel()
#endif
            .RunApplication(new PicasaApplication(), args);
    }
}
