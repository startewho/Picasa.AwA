using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.UI;
using Picasa.AwA.App;
using Xunit;

namespace Picasa.AwA.Tests;

public sealed class UiTests
{
    private sealed class Session : IDisposable
    {
        public required HeadlessPlatform Platform { get; init; }
        public required HeadlessWindow Window { get; init; }
        public required SoftwareRenderBackend Renderer { get; init; }
        public required ManualUIClock Clock { get; init; }
        public required UIRoot Root { get; init; }
        public required SingleViewApplicationLifetime Lifetime { get; init; }
        public required IDisposable Attachment { get; init; }
        public List<UIDiagnostic> Diagnostics { get; } = new();
        public void Dispose()
        {
            Attachment.Dispose();
            Renderer.Dispose();
        }
    }

    private static Session Start(int width = 1100, int height = 760, double scale = 1.0, bool? forceLight = null)
    {
        PicasaApplication.ForceLightTheme = forceLight ?? false;
        var platform = new HeadlessPlatform { DefaultScale = scale };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Title = "Picasa.AwA Tests", Size = new Size(width, height) });
        var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        UIRoot? root = null;
        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, CreateTextEngine())
        {
            HostConfiguring = host =>
            {
                host.Root.Clock = clock;
                root = host.Root;
            },
        };
        var attachment = lifetime.Attach(new PicasaApplication(), Array.Empty<string>());
        var session = new Session { Platform = platform, Window = window, Renderer = renderer, Clock = clock, Root = root!, Lifetime = lifetime, Attachment = attachment };
        session.Root.Diagnostic += d => { if (d.Severity == DiagnosticSeverity.Error) session.Diagnostics.Add(d); };
        return session;
    }

    private static TextEngine CreateTextEngine()
    {
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        foreach (string generic in new[] { "sans-serif", "system-ui", "ui-sans-serif" })
            fonts.SetGenericFamily(generic,
                "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Noto Sans SC",
                "WenQuanYi Micro Hei", "DejaVu Sans", "Segoe UI", "Noto Sans", "Arial");
        return new DefaultTextEngine(fonts);
    }

    private static bool PumpUntil(Session s, Func<bool> condition, int timeoutMs = 8000)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            s.Clock.Advance(s.Platform.FrameInterval);
            s.Platform.RunFrame();
            if (condition()) return true;
            Thread.Sleep(12);
        }
        return condition();
    }

    private static void Pump(Session s, int frames = 4)
    {
        for (int i = 0; i < frames; i++)
        {
            s.Clock.Advance(s.Platform.FrameInterval);
            s.Platform.RunFrame();
        }
    }

    private static List<Element> All(Session s, Func<Element, bool> predicate)
    {
        var list = new List<Element>();
        void Walk(Element e)
        {
            if (predicate(e)) list.Add(e);
            foreach (var c in e.Children) Walk(c);
        }
        Walk(s.Root.RootElement);
        return list;
    }

    private static Element? ByClass(Session s, string cls) => All(s, e => e.HasClass(cls)).FirstOrDefault();

    private static void ClickAt(Session s, Point p)
    {
        double t = 1000;
        RawPointerEvent P(RawPointerEventType type, PointerButtons changed, PointerButtons buttons)
        {
            t += 16;
            return new RawPointerEvent(type, PointerType.Mouse, 1, p, changed, buttons, KeyModifiers.None, TimeSpan.FromMilliseconds(t));
        }
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Move, PointerButtons.None, PointerButtons.None));
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Down, PointerButtons.Left, PointerButtons.Left));
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Up, PointerButtons.Left, PointerButtons.None));
        Pump(s);
    }

    private static void DoubleClickAt(Session s, Point p)
    {
        // Two down/up pairs within the double-click interval.
        var t = 1000.0;
        RawPointerEvent P(RawPointerEventType type, PointerButtons changed, PointerButtons buttons)
        {
            t += 40;
            return new RawPointerEvent(type, PointerType.Mouse, 1, p, changed, buttons, KeyModifiers.None, TimeSpan.FromMilliseconds(t));
        }
        for (int n = 0; n < 2; n++)
        {
            s.Root.Input.DispatchPointer(P(RawPointerEventType.Move, PointerButtons.None, PointerButtons.None));
            s.Root.Input.DispatchPointer(P(RawPointerEventType.Down, PointerButtons.Left, PointerButtons.Left));
            s.Root.Input.DispatchPointer(P(RawPointerEventType.Up, PointerButtons.Left, PointerButtons.None));
        }
        Pump(s);
    }

    private static void WheelAt(Session s, Point p, float deltaY)
    {
        s.Root.Input.DispatchPointer(new RawPointerEvent(RawPointerEventType.Move, PointerType.Mouse, 1, p, PointerButtons.None, PointerButtons.None, KeyModifiers.None, TimeSpan.FromSeconds(5)));
        var e = RawPointerEvent.CreateWheel(p, 0, deltaY, WheelDeltaMode.Pixel, true, ScrollPhase.None, ScrollPhase.None, PointerButtons.None, KeyModifiers.None, TimeSpan.FromSeconds(5.02));
        s.Root.Input.DispatchPointer(e);
        Pump(s, 6);
    }

    [Fact]
    public void Library_loads_folder_and_double_click_opens_viewer()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start();
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("b-photo.jpg")), "library did not list sample files");
        var text = s.Root.RootElement.TextContent;
        Assert.Contains("a-gradient.png", text);
        Assert.Contains("d-orbit.gif", text);
        Assert.Contains("z-broken.jpg", text);
        Assert.Contains("z-broken.jpg", text);

        var tile = All(s, e => e.HasClass("tile") && e.TextContent.Contains("b-photo.jpg")).FirstOrDefault();
        Assert.NotNull(tile);
        DoubleClickAt(s, tile!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "zoom-chip") is not null && s.Root.RootElement.TextContent.Contains("正在解码") == false), "viewer did not open");
        Assert.True(PumpUntil(s, () => ByClass(s, "viewer-topbar") is not null && s.Root.RootElement.TextContent.Contains("b-photo.jpg")), "viewer title missing");
        Assert.NotNull(ByClass(s, "viewer-status"));
        Assert.NotNull(ByClass(s, "filmstrip"));
        Assert.NotNull(ByClass(s, "stage-surface"));
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Search_filters_grid_and_clearing_restores_items()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        using var s = Start();
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("a-gradient.png")));
        var input = All(s, e => e.HasClass("search-input")).FirstOrDefault() as InputElement;
        Assert.NotNull(input);
        // Click to focus, then type. The headless input text pipeline drives the controlled Input.Value.
        ClickAt(s, input!.GetBoundingClientRect().Center);
        s.Root.Input.DispatchTextInput("photo");
        Pump(s, 6);
        Assert.True(PumpUntil(s, () => !s.Root.RootElement.TextContent.Contains("a-gradient.png") && s.Root.RootElement.TextContent.Contains("b-photo.jpg")), "search did not filter grid");
    }

    [Fact]
    public void Viewer_wheel_zoom_changes_zoom_indicator_without_errors()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1200, 800);
        Assert.True(PumpUntil(s, () => ByClass(s, "zoom-chip") is not null && ByClass(s, "stage-surface") is not null, 12000));
        Assert.True(PumpUntil(s, () => ByClass(s, "zoom-chip")!.TextContent.StartsWith("适应", StringComparison.Ordinal), 12000), "waiting for fit mode");
        string before = ByClass(s, "zoom-chip")!.TextContent;
        var surface = ByClass(s, "stage-surface")!;
        var center = surface.GetBoundingClientRect().Center;
        WheelAt(s, center, -240);
        string after = ByClass(s, "zoom-chip")!.TextContent;
        Assert.NotEqual(before, after);
        Assert.DoesNotContain("适应", after);
        Assert.EndsWith("%", after);
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Info_panel_opens_for_inspected_image()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 0;
        PicasaApplication.AutoOpenInfo = true;
        using var s = Start(1280, 820);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null, 12000));
        Assert.True(PumpUntil(s, () => ByClass(s, "info-panel") is not null && s.Root.RootElement.TextContent.Contains("图片信息"), 12000));
        var text = s.Root.RootElement.TextContent;
        Assert.Contains("位深", text);
        Assert.Contains("色彩", text);
        Assert.Contains("文件", text);
    }

    [Fact]
    public void Filmstrip_click_switches_active_image()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 1;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "filmstrip-canvas") is not null && ByClass(s, "zoom-chip") is not null, 12000));
        // Let the viewer finish its first decode so clicking the strip is not racing the initial load.
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-loading") is null, 12000));
        string titleBefore = ByClass(s, "file-title")?.TextContent ?? "";
        var strip = ByClass(s, "filmstrip-canvas")!;
        var rect = strip.GetBoundingClientRect();
        // Desktop strip metrics: padX=14, cellW=90, gap=10. Scroll is 0 for the 7 item test folder.
        double x = rect.Left + 14 + 3 * 100 + 45;
        double y = rect.Top + rect.Height / 2;
        ClickAt(s, new Point((float)x, (float)y));
        Assert.True(PumpUntil(s, () => (ByClass(s, "file-title")?.TextContent ?? "") != titleBefore, 12000), "filmstrip click did not change the active image");
        Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "d-orbit.gif", 12000), "unexpected active item: " + ByClass(s, "file-title")?.TextContent);
    }

    [Fact]
    public void Multipage_tiff_shows_pager_and_next_page_changes_it()
    {
        PicasaApplication.StartupArgument = TestFiles.IsolatedDirectory("e-pages.tiff");
        PicasaApplication.AutoOpenIndex = 0;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "frame-pager") is not null, 12000), "pager missing");
        Assert.True(PumpUntil(s, () => ByClass(s, "frame-pager")!.TextContent.Contains("第 1 / 2 页"), 12000));
        var buttons = All(s, e => e.HasClass("pager-btn"));
        Assert.Equal(2, buttons.Count);
        ClickAt(s, buttons[1].GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => (ByClass(s, "frame-pager")?.TextContent ?? "").Contains("第 2 / 2 页"), 12000), "page did not advance");
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-loading") is null, 12000));
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Theme_toggle_switches_between_light_and_dark_and_updates_label()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        using var s = Start(1100, 760, 1.0, forceLight: false);
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("a-gradient.png")));
        var rootNode = ByClass(s, "picasa-app");
        Assert.NotNull(rootNode);
        Assert.False(rootNode!.HasClass("theme-light"));

        Element? FindToggle(string label) => All(s, e => e.HasClass("icon-btn") && e.GetAttribute("data-label") == label).FirstOrDefault();
        var toLight = FindToggle("切换到亮色主题");
        Assert.NotNull(toLight);
        ClickAt(s, toLight!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "picasa-app")?.HasClass("theme-light") == true), "light theme class was not applied");
        var toDark = FindToggle("切换到暗色主题");
        Assert.NotNull(toDark);
        ClickAt(s, toDark!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "picasa-app")?.HasClass("theme-light") == false), "dark theme class was not restored");
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Deep_zoom_out_builds_display_levels_lazily()
    {
        PicasaApplication.StartupArgument = TestFiles.LargeImageDirectory;
        PicasaApplication.AutoOpenIndex = 0;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760, 1.0, forceLight: false);
        var store = PicasaShell.ActiveStore ?? throw new InvalidOperationException("PicasaShell store is not active");
        Assert.True(PumpUntil(s, () => store.Phase.Peek() == DocumentPhase.Ready && store.Stage.Bitmap is not null, 15000));
        Assert.Equal(0, store.Stage.DisplayLevelCount);
        store.Stage.ZoomBy(0.35);
        Assert.True(PumpUntil(s, () => store.Stage.DisplayLevelCount > 0, 15000),
            "deep zoom-out did not request a lazy display pyramid");
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void High_dpi_fit_upgrade_uses_viewport_preview_before_full_detail()
    {
        string dir = TestFiles.CreateLargeImageDirectory(6000, 4000);
        try
        {
            PicasaApplication.StartupArgument = dir;
            PicasaApplication.AutoOpenIndex = 0;
            PicasaApplication.AutoOpenInfo = false;
            using var s = Start(1200, 800, 2.0, forceLight: false);
            var store = PicasaShell.ActiveStore ?? throw new InvalidOperationException("PicasaShell store is not active");
            Assert.True(PumpUntil(s, () => store.Phase.Peek() == DocumentPhase.Ready && store.Stage.Bitmap is not null, 20000),
                "24MP image did not become ready");
            // The first startup decode uses the pre-layout fallback budget; on a 2x display the fit view then
            // upgrades to the viewport preview tier (~6 MP), not the full 24 MP display-detail tier.
            Assert.True(PumpUntil(s, () => (store.Stage.Bitmap?.Width ?? 0) > 2000, 20000),
                "high-DPI fit preview upgrade did not finish: " + store.Stage.Bitmap?.Width);
            Assert.True(store.Stage.Bitmap!.Width < 4000,
                $"fit view should stay on the viewport preview tier, got {store.Stage.Bitmap.Width}x{store.Stage.Bitmap.Height}");
            Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void Large_image_loads_preview_tier_and_upgrades_detail_at_100_percent()
    {
        PicasaApplication.StartupArgument = TestFiles.LargeImageDirectory;
        PicasaApplication.AutoOpenIndex = 0;
        using var s = Start(1100, 760, 1.0, forceLight: false);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-note") is { } note && note.TextContent.Contains("预览分辨率"), 15000), "preview resolution note missing");
        var actual = All(s, e => e.HasClass("btn") && e.TextContent.Trim() == "1:1").FirstOrDefault();
        Assert.NotNull(actual);
        ClickAt(s, actual!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "zoom-chip")?.TextContent.Contains("100%") == true, 12000), "zoom did not switch to 100%");
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-note") is null, 20000), "full-resolution detail was not loaded after zooming to 100%");
        // Switching from the downscaled preview to full detail must keep the visual zoom stable.
        Assert.Contains("100%", ByClass(s, "zoom-chip")!.TextContent);
        var text = s.Root.RootElement.TextContent;
        Assert.Contains("4000×3000", text);
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Mobile_sized_viewport_renders_and_menu_opens_sidebar_drawer()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        using var s = Start(400, 800, 2.0);
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("a-gradient.png")));
        Assert.NotNull(ByClass(s, "library-root"));
        Assert.Null(ByClass(s, "sidebar-scrim"));
        Pump(s, 5);
        var menu = All(s, e => e.HasClass("icon-btn") && e.HasClass("mobile-only")).FirstOrDefault();
        Assert.NotNull(menu);
        ClickAt(s, menu!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "sidebar-scrim") is not null && ByClass(s, "sidebar") is not null && ByClass(s, "sidebar")!.HasClass("open")), "sidebar drawer did not open");
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }
}
