using System;
using System.Globalization;
using System.IO;
using System.Threading;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.UI;
using Picasa.AwA.App;

namespace Picasa.AwA.Preview;

public static class Program
{
    public static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");

        string? gen = Option(args, "--gen");
        if (gen is not null)
        {
            SampleImages.Generate(gen);
            Console.WriteLine("Generated sample images in " + gen);
            return 0;
        }
        string? genIcons = Option(args, "--gen-icons");
        if (genIcons is not null)
        {
            IconFiles.Generate(genIcons);
            Console.WriteLine("Generated app icons in " + genIcons);
            return 0;
        }
        string? genBig = Option(args, "--gen-big");
        if (genBig is not null)
        {
            SampleImages.GenerateBig(genBig);
            Console.WriteLine("Generated 24MP sample in " + genBig);
            return 0;
        }

        string? folder = Option(args, "--folder");
        string outPath = Option(args, "--out") ?? "artifacts/preview.png";
        int width = IntOption(args, "--width", 1440);
        int height = IntOption(args, "--height", 900);
        double scale = DoubleOption(args, "--scale", 1.0);
        int viewer = IntOption(args, "--viewer", -1);
        int frames = IntOption(args, "--frames", 70);
        int delayMs = IntOption(args, "--delay", 25);

        PicasaApplication.StartupArgument = folder;
        PicasaApplication.AutoOpenIndex = viewer;
        PicasaApplication.AutoOpenInfo = Array.IndexOf(args, "--info") >= 0;
        PicasaApplication.AutoExtractQr = Array.IndexOf(args, "--qr") >= 0;
        PicasaApplication.ForceLightTheme = Array.IndexOf(args, "--light") >= 0;

        var platform = new HeadlessPlatform { DefaultScale = scale };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Title = "Picasa.AwA", Size = new Size(width, height) });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        int errors = 0;
        var diagnostics = new System.Collections.Generic.List<string>();

        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, CreateTextEngine())
        {
            HostConfiguring = host =>
            {
                host.Root.Clock = clock;
                host.Root.Diagnostic += d =>
                {
                    if (d.Severity == DiagnosticSeverity.Error)
                    {
                        errors++;
                        diagnostics.Add(d.ToString());
                        Console.Error.WriteLine(d);
                    }
                };
            },
        };

        using var session = lifetime.Attach(new PicasaApplication(), Array.Empty<string>());
        for (int i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            Thread.Sleep(delayMs);
        }

        var framebuffer = window.Framebuffer ?? throw new InvalidOperationException("No frame was rendered.");
        string full = Path.GetFullPath(outPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        PngCodec.Save(framebuffer, full);
        Console.WriteLine($"Wrote {full} ({framebuffer.Width}x{framebuffer.Height}, errors={errors})");
        return errors == 0 ? 0 : 1;
    }

    private static TextEngine CreateTextEngine()
    {
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        foreach (string generic in new[] { "sans-serif", "system-ui", "ui-sans-serif", "serif", "monospace", "ui-monospace" })
            fonts.SetGenericFamily(generic, "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI", "Noto Sans SC", "Noto Sans", "Arial");
        return new DefaultTextEngine(fonts);
    }

    private static string? Option(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static int IntOption(string[] args, string name, int fallback) =>
        int.TryParse(Option(args, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

    private static double DoubleOption(string[] args, string name, double fallback) =>
        double.TryParse(Option(args, name), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;
}
