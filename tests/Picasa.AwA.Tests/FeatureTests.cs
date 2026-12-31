using System;
using System.Collections.Generic;
using System.Diagnostics;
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
using Picasa.AwA.Core;
using Xunit;

namespace Picasa.AwA.Tests;

public sealed class FeatureTests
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
            Thread.Sleep(8);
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

    private static InputElement? InputByClass(Session s, string cls)
    {
        var host = ByClass(s, cls);
        if (host is null) return null;
        if (host is InputElement direct) return direct;
        var stack = new Stack<Element>();
        stack.Push(host);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (current is InputElement input) return input;
            foreach (var child in current.Children) stack.Push(child);
        }
        return null;
    }

    private static Element? DescendantByClass(Element root, string cls)
    {
        foreach (var child in root.Children)
        {
            if (child.HasClass(cls)) return child;
            var found = DescendantByClass(child, cls);
            if (found is not null) return found;
        }
        return null;
    }

    private static AppStore StoreOf(Session s) =>
        PicasaShell.ActiveStore ?? throw new InvalidOperationException("PicasaShell store is not active");

    private static void ClickAt(Session s, Point p, PointerButtons button = PointerButtons.Left)
    {
        double t = 1000;
        RawPointerEvent P(RawPointerEventType type, PointerButtons changed, PointerButtons buttons)
        {
            t += 16;
            return new RawPointerEvent(type, PointerType.Mouse, 1, p, changed, buttons, KeyModifiers.None, TimeSpan.FromMilliseconds(t));
        }
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Move, PointerButtons.None, PointerButtons.None));
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Down, button, button));
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Up, button, PointerButtons.None));
        Pump(s);
    }

    private static void Drag(Session s, Point from, Point to, int steps = 4, double durationMs = 64)
    {
        double t = 2000;
        RawPointerEvent P(RawPointerEventType type, PointerButtons changed, PointerButtons buttons, Point p, double timeMs)
            => new(type, PointerType.Mouse, 1, p, changed, buttons, KeyModifiers.None, TimeSpan.FromMilliseconds(timeMs));
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Move, PointerButtons.None, PointerButtons.None, from, t));
        t += 8;
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Down, PointerButtons.Left, PointerButtons.Left, from, t));
        for (int i = 1; i <= steps; i++)
        {
            t += durationMs / steps;
            float k = i / (float)steps;
            var p = new Point(from.X + (to.X - from.X) * k, from.Y + (to.Y - from.Y) * k);
            s.Root.Input.DispatchPointer(P(RawPointerEventType.Move, PointerButtons.None, PointerButtons.Left, p, t));
        }
        t += 8;
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Up, PointerButtons.Left, PointerButtons.None, to, t));
    }

    [Fact]
    public void Right_click_grid_tile_opens_menu_copy_image_and_escape_closes()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start();
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("b-photo.jpg")));
        var tile = All(s, e => e.HasClass("tile") && e.TextContent.Contains("b-photo.jpg")).FirstOrDefault();
        Assert.NotNull(tile);
        ClickAt(s, tile!.GetBoundingClientRect().Center, PointerButtons.Right);
        Assert.True(PumpUntil(s, () => ByClass(s, "context-menu") is not null), "context menu did not open");
        var menu = ByClass(s, "context-menu")!;
        Assert.Contains("复制图片", menu.TextContent);
        Assert.Contains("幻灯片播放", menu.TextContent);
        Assert.Contains("收藏", menu.TextContent);
        var copy = All(s, e => e.HasClass("ctx-item") && e.GetAttribute("data-action") == "copy-image").FirstOrDefault();
        Assert.NotNull(copy);
        ClickAt(s, copy!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => s.Platform.HeadlessClipboard.ImageSize is not null, 12000), "clipboard image was not written");
        Assert.Null(ByClass(s, "context-menu"));
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));

        // Escape closes a reopened menu.
        ClickAt(s, tile.GetBoundingClientRect().Center, PointerButtons.Right);
        Assert.True(PumpUntil(s, () => ByClass(s, "context-menu") is not null));
        Assert.NotNull(StoreOf(s).ContextMenu.Peek());
        s.Window.TypeKey(PhysicalKey.Escape);
        Pump(s, 2);
        Assert.True(StoreOf(s).ContextMenu.Peek() is null, "store menu state did not close");
        Assert.Null(ByClass(s, "context-menu"));
    }

    [Fact]
    public void Viewer_context_menu_copies_image_and_file_to_clipboard()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1200, 800);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "zoom-chip") is not null, 12000));
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-loading") is null, 12000));
        var surface = ByClass(s, "stage-surface")!;
        ClickAt(s, surface.GetBoundingClientRect().Center, PointerButtons.Right);
        Assert.True(PumpUntil(s, () => ByClass(s, "context-menu") is not null), "stage context menu did not open");
        var menu = ByClass(s, "context-menu")!;
        Assert.Contains("移到回收站", menu.TextContent);
        Assert.Contains("复制文件", menu.TextContent);
        var copy = All(s, e => e.HasClass("ctx-item") && e.GetAttribute("data-action") == "copy-image").FirstOrDefault();
        Assert.NotNull(copy);
        ClickAt(s, copy!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => s.Platform.HeadlessClipboard.ImageSize is not null), "clipboard image was not written");
        Assert.Null(ByClass(s, "context-menu"));

        ClickAt(s, surface.GetBoundingClientRect().Center, PointerButtons.Right);
        Assert.True(PumpUntil(s, () => ByClass(s, "context-menu") is not null));
        var copyFile = All(s, e => e.HasClass("ctx-item") && e.GetAttribute("data-action") == "copy-file").FirstOrDefault();
        Assert.NotNull(copyFile);
        ClickAt(s, copyFile!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => s.Platform.HeadlessClipboard.Files.Count == 1), "clipboard file was not written");
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Delete_removes_non_disk_item_and_advances_viewer()
    {
        var store = new AppStore();
        var a = new MediaItem { Id = "a", Name = "a.jpg", Location = "a.jpg", FilePath = null, CanDelete = false };
        var b = new MediaItem { Id = "b", Name = "b.jpg", Location = "b.jpg", FilePath = null, CanDelete = false };
        store.Entries.Value = [new MediaEntry(a, null, ExifInfo.Empty, null), new MediaEntry(b, null, ExifInfo.Empty, null)];
        store.SelectedId.Value = "a";
        store.DeleteItem(a);
        Assert.Single(store.Entries.Value);
        Assert.Equal("b", store.Entries.Value[0].Item.Id);
        Assert.Equal("", store.SelectedId.Value);
        Assert.Contains("从列表移除", store.ToastText.Value);
        store.Shutdown();
    }

    [Fact]
    public void Slideshow_advances_and_pauses_and_escape_exits()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "stage-loading") is null, 12000));
        var store = StoreOf(s);
        store.SetSlideshowInterval(1);
        string titleBefore = ByClass(s, "file-title")?.TextContent ?? "";
        var slideBtn = All(s, e => e.HasClass("icon-btn") && e.GetAttribute("data-label") == "幻灯片播放").FirstOrDefault();
        Assert.NotNull(slideBtn);
        ClickAt(s, slideBtn!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "slideshow-overlay") is not null), "slideshow overlay missing");
        Assert.Null(ByClass(s, "viewer-topbar"));
        Assert.Null(ByClass(s, "filmstrip"));
        string initialSlide = ByClass(s, "slideshow-name")?.TextContent ?? "";
        Assert.Contains("b-photo.jpg", initialSlide);
        Assert.True(PumpUntil(s, () => (ByClass(s, "slideshow-name")?.TextContent ?? "").Contains("c-web.webp"), 12000), "slideshow did not advance: " + ByClass(s, "slideshow-name")?.TextContent);
        // Pause stops advancing.
        var pauseBtn = All(s, e => e.HasClass("icon-btn") && e.GetAttribute("data-label") == "暂停幻灯片").FirstOrDefault();
        Assert.NotNull(pauseBtn);
        ClickAt(s, pauseBtn!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "slideshow-overlay")!.TextContent.Contains("已暂停")));
        string paused = ByClass(s, "slideshow-name")?.TextContent ?? "";
        Pump(s, 90);
        Assert.Equal(paused, ByClass(s, "slideshow-name")?.TextContent);
        Assert.Contains("c-web.webp", paused);
        // Escape leaves slideshow and restores normal viewer chrome.
        s.Window.TypeKey(PhysicalKey.Escape);
        Assert.True(PumpUntil(s, () => ByClass(s, "slideshow-overlay") is null && ByClass(s, "viewer-topbar") is not null), "escape did not exit slideshow");
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public async System.Threading.Tasks.Task Drag_drop_shows_overlay_and_opens_dropped_image_and_folder()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("a-gradient.png")));
        var pos = new Point(550, 380);
        string singleDir = TestFiles.IsolatedDirectory("b-photo.jpg");
        string singlePath = Path.Combine(singleDir, "b-photo.jpg");
        var storageFile = await s.Platform.HeadlessStorageProvider.TryGetFileFromPathAsync(singlePath);
        Assert.NotNull(storageFile);
        var data = new DataTransfer { Files = new[] { storageFile! } };
        Assert.Equal(DragDropEffects.Copy, s.Window.SendDragEnter(data, pos, DragDropEffects.Copy));
        Pump(s, 2);
        Assert.NotNull(ByClass(s, "drop-overlay"));
        Assert.Equal(DragDropEffects.Copy, s.Window.SendDragOver(data, pos, DragDropEffects.Copy));
        Assert.Equal(DragDropEffects.Copy, s.Window.SendDrop(data, pos, DragDropEffects.Copy));
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "file-title")?.TextContent == "b-photo.jpg", 12000), "dropped image did not open in viewer");
        Assert.True(PumpUntil(s, () => ByClass(s, "drop-overlay") is null));

        // Dropping a folder switches to library and scans it.
        string folder = TestFiles.CreateLargeImageDirectory(64, 48);
        var folderData = new DataTransfer { Text = folder };
        Assert.Equal(DragDropEffects.Copy, s.Window.SendDragEnter(folderData, pos, DragDropEffects.Copy));
        Assert.Equal(DragDropEffects.Copy, s.Window.SendDrop(folderData, pos, DragDropEffects.Copy));
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "file-title")?.TextContent == "large-photo.jpg", 12000), "dropped folder did not auto-open first image");
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Pinch_gesture_zooms_stage_and_inertia_continues_pan_after_release()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "stage-loading") is null, 12000));
        var store = StoreOf(s);
        var surface = ByClass(s, "stage-surface")!;
        var rect = surface.GetBoundingClientRect();
        var focus = rect.Center;

        // Platform/trackpad pinch around the stage center.
        double t = 5000;
        s.Window.SendGesture(RawGestureEvent.CreatePinch(RawGesturePhase.Began, focus, 1f, 0f, KeyModifiers.None, TimeSpan.FromMilliseconds(t)));
        t += 16;
        s.Window.SendGesture(RawGestureEvent.CreatePinch(RawGesturePhase.Changed, focus, 1.5f, 0.5f, KeyModifiers.None, TimeSpan.FromMilliseconds(t)));
        t += 16;
        s.Window.SendGesture(RawGestureEvent.CreatePinch(RawGesturePhase.Ended, focus, 1.5f, 0f, KeyModifiers.None, TimeSpan.FromMilliseconds(t)));
        Pump(s, 4);
        Assert.False(store.Stage.IsFitMode);
        Assert.Contains("150%", ByClass(s, "zoom-chip")?.TextContent ?? "");

        // Zoom in further so the image overflows the viewport and can pan.
        store.Stage.ZoomBy(2.0);
        Pump(s, 2);
        double txBeforeDrag = store.Stage.Tx;
        Drag(s, rect.Center, new Point(rect.Center.X - 180, rect.Center.Y), steps: 4, durationMs: 64);
        Pump(s, 1);
        double txAfterRelease = store.Stage.Tx;
        Assert.True(Math.Abs(txAfterRelease - txBeforeDrag) > 50, $"drag did not pan the stage: {txBeforeDrag} -> {txAfterRelease}, scale={store.Stage.Scale}, viewport={store.Stage.ViewportWidth}x{store.Stage.ViewportHeight}");
        // Inertia keeps panning after pointer release.
        Pump(s, 8);
        double txAfterInertia = store.Stage.Tx;
        Assert.True(txAfterInertia < txAfterRelease - 5, $"inertia did not continue panning: {txAfterRelease} -> {txAfterInertia}");
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Touch_two_pointer_pinch_zooms_stage_via_gesture_recognizer()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "stage-loading") is null, 12000));
        var store = StoreOf(s);
        var surface = ByClass(s, "stage-surface")!;
        var rect = surface.GetBoundingClientRect();
        var center = rect.Center;
        double t = 7000;
        RawPointerEvent P(RawPointerEventType type, long id, Point pos, PointerButtons changed, PointerButtons buttons)
        {
            t += 16;
            return new RawPointerEvent(type, PointerType.Touch, id, pos, changed, buttons, KeyModifiers.None, TimeSpan.FromMilliseconds(t));
        }
        var p1 = new Point(center.X - 30, center.Y);
        var p1b = new Point(center.X - 60, center.Y);
        var p2 = new Point(center.X + 30, center.Y);
        var p2b = new Point(center.X + 90, center.Y);
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Down, 1, p1, PointerButtons.Left, PointerButtons.Left));
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Down, 2, p2, PointerButtons.Left, PointerButtons.Left));
        // Distance 60 -> 120 (scale 2.0), then 120 -> 150 (scale 2.5): cumulative zoom must be 250%, not 300%.
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Move, 2, p2b, PointerButtons.None, PointerButtons.Left));
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Move, 1, p1b, PointerButtons.None, PointerButtons.Left));
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Up, 2, p2b, PointerButtons.Left, PointerButtons.None));
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Up, 1, p1b, PointerButtons.Left, PointerButtons.None));
        Pump(s, 4);
        Assert.False(store.Stage.IsFitMode);
        Assert.Contains("250%", ByClass(s, "zoom-chip")?.TextContent ?? "");
        double txAfterPinch = store.Stage.Tx;
        Pump(s, 8);
        Assert.Equal(txAfterPinch, store.Stage.Tx, 3);
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Keyboard_F5_starts_slideshow_from_library_and_escape_restores_viewer()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start();
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("a-gradient.png")));
        s.Window.TypeKey(PhysicalKey.F5);
        Assert.True(PumpUntil(s, () => ByClass(s, "slideshow-overlay") is not null && ByClass(s, "stage-surface") is not null, 12000), "F5 did not start slideshow");
        s.Window.TypeKey(PhysicalKey.Escape);
        Assert.True(PumpUntil(s, () => ByClass(s, "slideshow-overlay") is null && ByClass(s, "viewer-topbar") is not null));
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Touch_swipe_at_fit_switches_to_next_and_previous_image()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "stage-loading") is null, 12000));
        var surface = ByClass(s, "stage-surface")!;
        var center = surface.GetBoundingClientRect().Center;
        double t = 9000;
        void Swipe(double fromX, double toX)
        {
            RawPointerEvent P(RawPointerEventType type, double x, PointerButtons changed, PointerButtons buttons)
            {
                t += 16;
                return new RawPointerEvent(type, PointerType.Touch, 0, new Point((float)x, center.Y), changed, buttons, KeyModifiers.None, TimeSpan.FromMilliseconds(t));
            }
            s.Root.Input.DispatchPointer(P(RawPointerEventType.Down, fromX, PointerButtons.Left, PointerButtons.Left));
            s.Root.Input.DispatchPointer(P(RawPointerEventType.Move, (fromX + toX) / 2, PointerButtons.None, PointerButtons.Left));
            s.Root.Input.DispatchPointer(P(RawPointerEventType.Move, toX, PointerButtons.None, PointerButtons.Left));
            s.Root.Input.DispatchPointer(P(RawPointerEventType.Up, toX, PointerButtons.Left, PointerButtons.None));
        }
        Swipe(center.X + 90, center.X - 90);
        Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "c-web.webp", 12000), "swipe left did not open next image: " + ByClass(s, "file-title")?.TextContent);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-loading") is null, 12000));
        Swipe(center.X - 90, center.X + 90);
        Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "b-photo.jpg", 12000), "swipe right did not open previous image: " + ByClass(s, "file-title")?.TextContent);
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Single_click_tile_browses_and_folder_load_can_auto_open_first()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start();
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("b-photo.jpg")));
        var tile = All(s, e => e.HasClass("tile") && e.TextContent.Contains("b-photo.jpg")).FirstOrDefault();
        Assert.NotNull(tile);
        ClickAt(s, tile!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "file-title")?.TextContent == "b-photo.jpg", 12000), "single click did not open viewer");
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-loading") is null, 12000));

        var store = StoreOf(s);
        _ = store.LoadFolderAsync(TestFiles.SampleDirectory, enterFirst: true);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "file-title")?.TextContent == "a-gradient.png", 12000), "folder load with enterFirst did not browse first image: " + ByClass(s, "file-title")?.TextContent);
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Opening_image_does_not_flash_a_small_placeholder_before_fit()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("b-photo.jpg")));
        Pump(s, 6); // let grid thumbnails populate the cache
        var store = StoreOf(s);
        var entries = store.Entries.Peek();
        int index = -1;
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].Item.Name == "b-photo.jpg") { index = i; break; }
        Assert.True(index >= 0);
        store.EnterViewer(index);
        // EnterViewer loads synchronously up to starting the background decode: no thumbnail placeholder may be on the stage.
        Assert.False(store.Stage.IsPlaceholder);
        Assert.Null(store.Stage.Bitmap);
        Assert.True(PumpUntil(s, () => store.Stage.HasImage && !store.Stage.IsTransitionActive && store.Phase.Peek() == DocumentPhase.Ready, 12000));
        Assert.True(store.Stage.IsFitMode);
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    private sealed class TempSettingsAppPaths : AppPaths
    {
        private readonly string _root;
        public TempSettingsAppPaths(string root) : base("Picasa.AwA.Tests") { _root = root; }
        public override string AppData => EnsureDir(Path.Combine(_root, "data"));
        public override string Cache => EnsureDir(Path.Combine(_root, "cache"));
        private static string EnsureDir(string path) { Directory.CreateDirectory(path); return path; }
    }

    [Fact]
    public void Settings_page_toggles_windows_file_associations()
    {
        var fake = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool defaultsOpened = false;
        FileAssociationBridge.SupportedOverride = true;
        FileAssociationBridge.QueryOverride = () => fake.ToArray();
        FileAssociationBridge.SetOverride = (ext, on) =>
        {
            if (on) fake.Add(ext); else fake.Remove(ext);
            return null;
        };
        FileAssociationBridge.OpenDefaultAppsOverride = () => defaultsOpened = true;
        try
        {
            PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
            PicasaApplication.AutoOpenIndex = -1;
            PicasaApplication.AutoOpenInfo = false;
            using var s = Start();
            Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("b-photo.jpg")));
            var store = StoreOf(s);
            var settingsBtn = All(s, e => e.HasClass("icon-btn") && e.GetAttribute("data-label") == "设置").FirstOrDefault();
            Assert.NotNull(settingsBtn);
            ClickAt(s, settingsBtn!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-overlay") is not null && ByClass(s, "assoc-row") is not null), "settings page did not open");
            Assert.NotNull(ByClass(s, "settings-nav"));
            Assert.NotNull(ByClass(s, "settings-filter"));

            var pngRow = All(s, e => e.HasClass("assoc-row") && e.GetAttribute("data-format") == "png").FirstOrDefault();
            Assert.NotNull(pngRow);
            var pngSwitch = DescendantByClass(pngRow!, "assoc-switch");
            Assert.NotNull(pngSwitch);
            ClickAt(s, pngSwitch!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => fake.Contains("png") && fake.Contains("apng") && store.IsExtensionAssociated("png")), "png format switch did not associate");
            var pngAfter = All(s, e => e.HasClass("assoc-row") && e.GetAttribute("data-format") == "png").FirstOrDefault();
            Assert.NotNull(pngAfter);
            Assert.True(pngAfter!.HasClass("active"));

            var associateAll = ByClass(s, "settings-action-assoc-all");
            Assert.NotNull(associateAll);
            ClickAt(s, associateAll!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => fake.Count == FormatCatalog.AllExtensions.Count && store.AssociatedExtensions.Peek().Count == FormatCatalog.AllExtensions.Count), "associate all failed");
            var clearAll = ByClass(s, "settings-action-assoc-clear");
            Assert.NotNull(clearAll);
            ClickAt(s, clearAll!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => fake.Count == 0 && store.AssociatedExtensions.Peek().Count == 0), "clear associations failed");

            var defaults = ByClass(s, "settings-action-default-apps");
            Assert.NotNull(defaults);
            ClickAt(s, defaults!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => defaultsOpened), "default apps button did not invoke the bridge");

            var navExternal = ByClass(s, "settings-nav-external");
            Assert.NotNull(navExternal);
            ClickAt(s, navExternal!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-action-add-app") is not null), "left navigation did not switch to the external apps section");
            var navAssoc = ByClass(s, "settings-nav-associations");
            Assert.NotNull(navAssoc);
            ClickAt(s, navAssoc!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => ByClass(s, "assoc-row") is not null), "left navigation did not switch back to file associations");

            s.Window.TypeKey(PhysicalKey.Escape);
            Pump(s, 4);
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-overlay") is null && !store.SettingsOpen.Peek()), "escape did not close settings");
            Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
        }
        finally
        {
            FileAssociationBridge.SupportedOverride = null;
            FileAssociationBridge.QueryOverride = null;
            FileAssociationBridge.SetOverride = null;
            FileAssociationBridge.OpenDefaultAppsOverride = null;
        }
    }

    [Fact]
    public void Settings_page_adds_external_apps_and_context_menu_opens_with_them()
    {
        ExternalApp? launchedApp = null;
        string? launchedFile = null;
        ExternalAppBridge.LaunchOverride = (app, file) =>
        {
            launchedApp = app;
            launchedFile = file;
            return null;
        };
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start();
        var store = StoreOf(s);
        var initialApps = store.ExternalApps.Peek().ToArray();
        try
        {
            Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("b-photo.jpg")));
            var settingsBtn = All(s, e => e.HasClass("icon-btn") && e.GetAttribute("data-label") == "设置").FirstOrDefault();
            Assert.NotNull(settingsBtn);
            ClickAt(s, settingsBtn!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-overlay") is not null), "settings page did not open");
            var navExternal = ByClass(s, "settings-nav-external");
            Assert.NotNull(navExternal);
            ClickAt(s, navExternal!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-action-add-app") is not null), "external apps section did not open from navigation");
            var addOpen = ByClass(s, "settings-action-add-app");
            Assert.NotNull(addOpen);
            ClickAt(s, addOpen!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-name-input") is not null), "add program dialog did not open");

            var nameInput = InputByClass(s, "settings-name-input");
            var pathInput = InputByClass(s, "settings-path-input");
            var argsInput = InputByClass(s, "settings-args-input");
            Assert.NotNull(nameInput);
            Assert.NotNull(pathInput);
            Assert.NotNull(argsInput);
            ClickAt(s, nameInput!.GetBoundingClientRect().Center);
            s.Root.Input.DispatchTextInput("TestViewer");
            Pump(s, 2);
            ClickAt(s, pathInput!.GetBoundingClientRect().Center);
            s.Root.Input.DispatchTextInput("notepad.exe");
            Pump(s, 2);
            ClickAt(s, argsInput!.GetBoundingClientRect().Center);
            s.Root.Input.DispatchTextInput("--open {file}");
            Pump(s, 2);
            var saveBtn = ByClass(s, "settings-action-save-app");
            Assert.NotNull(saveBtn);
            ClickAt(s, saveBtn!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => store.ExternalApps.Peek().Any(a => a.Name == "TestViewer" && a.ExecutablePath == "notepad.exe" && a.Arguments == "--open {file}")), "external app was not added from the settings form: " + store.ToastText.Value);
            Assert.True(store.AddExternalApp("Second", "mspaint.exe", ""));
            Assert.True(PumpUntil(s, () => store.ExternalApps.Peek().Count == initialApps.Length + 2 && All(s, e => e.HasClass("app-card")).Count() >= initialApps.Length + 2), "second external app missing from list");

            var closeBtn = ByClass(s, "settings-back-btn");
            Assert.NotNull(closeBtn);
            ClickAt(s, closeBtn!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-overlay") is null), "settings did not close");

            var tile = All(s, e => e.HasClass("tile") && e.TextContent.Contains("b-photo.jpg")).FirstOrDefault();
            Assert.NotNull(tile);
            ClickAt(s, tile!.GetBoundingClientRect().Center, PointerButtons.Right);
            Assert.True(PumpUntil(s, () => ByClass(s, "context-menu") is not null), "context menu did not open");
            var menu = ByClass(s, "context-menu")!;
            Assert.Contains("用 TestViewer 打开", menu.TextContent);
            Assert.Contains("用 Second 打开", menu.TextContent);
            var entry = All(s, e => e.HasClass("ctx-item") && e.TextContent.Contains("用 TestViewer 打开")).FirstOrDefault();
            Assert.NotNull(entry);
            ClickAt(s, entry!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => launchedApp is { Name: "TestViewer" } && launchedFile == Path.Combine(TestFiles.SampleDirectory, "b-photo.jpg")), "configured external app was not launched with the image path");
            Assert.Null(ByClass(s, "context-menu"));
            Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
        }
        finally
        {
            ExternalAppBridge.LaunchOverride = null;
            var now = store.ExternalApps.Peek().ToList();
            for (int i = now.Count - 1; i >= 0; i--)
            {
                bool existed = initialApps.Any(a => a.Name == now[i].Name && a.ExecutablePath == now[i].ExecutablePath && a.Arguments == now[i].Arguments);
                if (!existed) store.RemoveExternalApp(i);
            }
        }
    }

    [Fact]
    public void External_apps_persist_and_argument_template_quotes_file_path()
    {
        string root = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string exe = Path.Combine(root, "fake-editor.exe");
        File.WriteAllText(exe, "");
        var store1 = new AppStore();
        var store2 = new AppStore();
        var store3 = new AppStore();
        try
        {
            var paths = new TempSettingsAppPaths(Path.Combine(root, "appdata"));
            store1.ConfigureStorage(paths);
            Assert.Empty(store1.ExternalApps.Peek());
            Assert.True(store1.AddExternalApp("Fake Editor", exe, "--new-window \"{file}\""));
            Assert.True(store1.AddExternalApp("Second Tool", exe, "-x {file}"));
            Assert.Equal(2, store1.ExternalApps.Peek().Count);

            store2.ConfigureStorage(paths);
            Assert.Equal(2, store2.ExternalApps.Peek().Count);
            var loaded = store2.ExternalApps.Peek()[0];
            Assert.Equal("Fake Editor", loaded.Name);
            Assert.Equal(exe, loaded.ExecutablePath);
            Assert.Equal("--new-window \"{file}\"", loaded.Arguments);

            string image = Path.Combine(root, "my image.png");
            Assert.Equal("--new-window \"" + image + "\"", ExternalAppBridge.BuildArguments(loaded, image));
            Assert.Equal("-x \"" + image + "\"", ExternalAppBridge.BuildArguments(store2.ExternalApps.Peek()[1], image));
            Assert.Equal("\"" + image + "\"", ExternalAppBridge.BuildArguments(new ExternalApp("Plain", exe), image));
            Assert.Equal("--flag \"" + image + "\"", ExternalAppBridge.BuildArguments(new ExternalApp("Flag", exe, "--flag"), image));

            Assert.True(store2.UpdateExternalApp(0, "Edited Editor", exe, "-y {file}"));
            store2.RemoveExternalApp(1);
            store3.ConfigureStorage(paths);
            Assert.Single(store3.ExternalApps.Peek());
            Assert.Equal("Edited Editor", store3.ExternalApps.Peek()[0].Name);
            Assert.Equal("-y {file}", store3.ExternalApps.Peek()[0].Arguments);
        }
        finally
        {
            store1.Shutdown();
            store2.Shutdown();
            store3.Shutdown();
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public void Desktop_mouse_back_button_returns_from_viewer_to_library()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "stage-loading") is null, 12000));
        var store = StoreOf(s);
        Assert.Equal(AppScreen.Viewer, store.Screen.Value);
        var p = new Point(550, 380);
        double t = 12000;
        RawPointerEvent P(RawPointerEventType type, PointerButtons changed, PointerButtons buttons)
        {
            t += 16;
            return new RawPointerEvent(type, PointerType.Mouse, 1, p, changed, buttons, KeyModifiers.None, TimeSpan.FromMilliseconds(t));
        }
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Down, PointerButtons.X1, PointerButtons.X1));
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Up, PointerButtons.X1, PointerButtons.None));
        Assert.True(PumpUntil(s, () => store.Screen.Value == AppScreen.Library && ByClass(s, "grid-scroll") is not null), "mouse back button did not return to library");
        Assert.Null(ByClass(s, "stage-surface"));
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Viewer_side_zone_click_switches_previous_and_next()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "stage-loading") is null, 12000));
        var store = StoreOf(s);
        var stage = store.Stage;
        Assert.True(PumpUntil(s, () => !stage.IsTransitionActive, 5000));
        var rect = ByClass(s, "stage-surface")!.GetBoundingClientRect();
        // Click well above the center arrow button: the whole vertical side strip must navigate.
        ClickAt(s, new Point(rect.Left + 20f, rect.Top + 60f));
        Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "a-gradient.png", 12000), "left side zone did not open previous image: " + ByClass(s, "file-title")?.TextContent);
        Assert.True(PumpUntil(s, () => !stage.IsTransitionActive, 5000));
        ClickAt(s, new Point(rect.Right - 20f, rect.Top + 60f));
        Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "b-photo.jpg", 12000), "right side zone did not open next image: " + ByClass(s, "file-title")?.TextContent);
        Assert.True(PumpUntil(s, () => !stage.IsTransitionActive, 5000));
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Switching_images_animates_slide_and_releases_outgoing_frame()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "stage-loading") is null, 12000));
        var store = StoreOf(s);
        var stage = store.Stage;
        Assert.True(PumpUntil(s, () => !stage.IsTransitionActive, 5000), "initial open fade-in did not settle");
        Assert.True(stage.HasImage);
        store.Next();
        Assert.True(stage.HasOutgoingFrame, "outgoing frame should stay visible while the next image decodes");
        Assert.Equal(1, stage.TransitionDirection);
        Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "c-web.webp" && stage.IsTransitionActive, 12000), "next image did not start its switch animation");
        Assert.True(stage.HasImage);
        Pump(s, 3);
        Assert.True(stage.TransitionProgress > 0 && stage.TransitionProgress < 1, $"switch animation should be mid-flight: {stage.TransitionProgress}");
        Assert.True(PumpUntil(s, () => !stage.IsTransitionActive, 5000), "switch animation did not finish");
        Assert.Equal(1.0, stage.TransitionProgress, 3);
        Assert.False(stage.HasOutgoingFrame);

        store.Previous();
        Assert.Equal(-1, stage.TransitionDirection);
        Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "b-photo.jpg" && stage.IsTransitionActive, 12000), "previous image did not start its switch animation");
        Assert.True(PumpUntil(s, () => !stage.IsTransitionActive, 5000));
        Assert.True(stage.HasImage);
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Filmstrip_touch_drag_continues_with_inertial_fling()
    {
        string dir = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "strip-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string source = Path.Combine(TestFiles.SampleDirectory, "a-gradient.png");
        for (int i = 0; i < 28; i++)
            File.Copy(source, Path.Combine(dir, $"img-{i:00}.png"));
        PicasaApplication.StartupArgument = dir;
        PicasaApplication.AutoOpenIndex = 0;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "filmstrip-canvas") is not null && ByClass(s, "stage-surface") is not null, 12000));
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-loading") is null, 12000));
        var canvas = ByClass(s, "filmstrip-canvas")!;
        var filmstrip = canvas.Owner as Filmstrip;
        Assert.NotNull(filmstrip);
        var rect = canvas.GetBoundingClientRect();
        var from = new Point(rect.Left + rect.Width * 0.65f, rect.Center.Y);
        var to = new Point(rect.Left + rect.Width * 0.35f, rect.Center.Y);
        double t = 4000;
        RawPointerEvent P(RawPointerEventType type, Point p, PointerButtons changed, PointerButtons buttons)
        {
            t += 16;
            return new RawPointerEvent(type, PointerType.Touch, 2, p, changed, buttons, KeyModifiers.None, TimeSpan.FromMilliseconds(t));
        }
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Down, from, PointerButtons.Left, PointerButtons.Left));
        for (int i = 1; i <= 4; i++)
        {
            float k = i / 4f;
            var p = new Point(from.X + (to.X - from.X) * k, from.Y);
            s.Root.Input.DispatchPointer(P(RawPointerEventType.Move, p, PointerButtons.None, PointerButtons.Left));
        }
        s.Root.Input.DispatchPointer(P(RawPointerEventType.Up, to, PointerButtons.Left, PointerButtons.None));
        Pump(s, 1);
        double afterRelease = filmstrip!.ScrollPosition;
        Assert.True(afterRelease > 20, $"filmstrip drag did not scroll: {afterRelease}");
        Pump(s, 8);
        Assert.True(filmstrip.ScrollPosition > afterRelease + 5, $"filmstrip fling did not continue: {afterRelease} -> {filmstrip.ScrollPosition}");
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Filmstrip_mouse_wheel_switches_previous_and_next_image()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "filmstrip-canvas") is not null && ByClass(s, "stage-surface") is not null && ByClass(s, "stage-loading") is null, 12000));
        var store = StoreOf(s);
        int initial = store.ActiveIndex.Peek();
        string initialTitle = ByClass(s, "file-title")?.TextContent ?? "";
        var canvas = ByClass(s, "filmstrip-canvas")!;
        var rect = canvas.GetBoundingClientRect();
        var position = new Point(rect.Center.X, rect.Center.Y);
        // Let the drawing surface's post-frame layout callback establish the strip metrics before sending wheel input.
        Pump(s, 2);

        s.Window.WheelNotches(position, 1f);
        Assert.True(PumpUntil(s, () => store.ActiveIndex.Peek() == initial + 1 && (ByClass(s, "file-title")?.TextContent ?? "") != initialTitle, 12000),
            "wheel down did not switch to the next image");
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-loading") is null, 12000));

        s.Window.WheelNotches(position, -1f);
        Assert.True(PumpUntil(s, () => store.ActiveIndex.Peek() == initial && ByClass(s, "file-title")?.TextContent == initialTitle, 12000),
            "wheel up did not switch back to the previous image");
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-loading") is null, 12000));
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Recycle_bin_moves_file_to_trash_on_unix()
    {
        if (OperatingSystem.IsWindows()) return;
        string root = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "trash-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string file = Path.Combine(root, "photo.jpg");
        File.WriteAllBytes(file, [1, 2, 3, 4]);
        string? oldHome = Environment.GetEnvironmentVariable("HOME");
        string? oldXdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        try
        {
            Environment.SetEnvironmentVariable("HOME", root);
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(root, ".local", "share"));
            Assert.True(RecycleBin.TryMoveToRecycleBin(file, out var error), error);
            Assert.False(File.Exists(file));
            if (OperatingSystem.IsLinux())
            {
                string trash = Path.Combine(root, ".local", "share", "Trash");
                Assert.True(File.Exists(Path.Combine(trash, "files", "photo.jpg")));
                Assert.True(File.Exists(Path.Combine(trash, "info", "photo.jpg.trashinfo")));
                Assert.Contains("Path=", File.ReadAllText(Path.Combine(trash, "info", "photo.jpg.trashinfo")));
            }
            else
            {
                Assert.True(File.Exists(Path.Combine(root, ".Trash", "photo.jpg")));
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("HOME", oldHome);
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", oldXdg);
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task Subfolder_setting_lists_nested_images_and_persists()
    {
        string root = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "subfolders-" + Guid.NewGuid().ToString("N"));
        string images = Path.Combine(root, "album");
        string nested = Path.Combine(images, "nested");
        string data = Path.Combine(root, "appdata");
        Directory.CreateDirectory(nested);
        File.Copy(Path.Combine(TestFiles.SampleDirectory, "a-gradient.png"), Path.Combine(images, "root.png"));
        File.Copy(Path.Combine(TestFiles.SampleDirectory, "b-photo.jpg"), Path.Combine(nested, "inner.jpg"));
        var previousDispatcher = Reactive.CurrentThreadDispatcher;
        // Direct AppStore tests do not have a UI host; keep State writes synchronous.
        Reactive.CurrentThreadDispatcher = null;
        var store = new AppStore();
        var store2 = new AppStore();
        try
        {
            var paths = new TempSettingsAppPaths(data);
            store.ConfigureStorage(paths);
            Assert.False(store.IncludeSubfolders.Peek());

            await store.LoadFolderAsync(images);
            store.DrainPosted();
            Assert.Single(store.Entries.Peek());
            Assert.Contains(store.Entries.Peek(), e => e.Item.Name == "root.png");
            Assert.DoesNotContain(store.Entries.Peek(), e => e.Item.Name == "inner.jpg");

            store.SetIncludeSubfolders(true);
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 8000)
            {
                store.DrainPosted();
                if (!store.IsBusy.Peek() && store.Entries.Peek().Any(e => e.Item.Name == "inner.jpg")) break;
                await System.Threading.Tasks.Task.Delay(20);
            }
            Assert.True(store.IncludeSubfolders.Peek());
            Assert.Equal(2, store.Entries.Peek().Count);
            Assert.Contains(store.Entries.Peek(), e => e.Item.Name == "inner.jpg");

            store2.ConfigureStorage(paths);
            Assert.True(store2.IncludeSubfolders.Peek());
        }
        finally
        {
            store.Shutdown();
            store2.Shutdown();
            Reactive.CurrentThreadDispatcher = previousDispatcher;
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public void Localization_catalogs_support_chinese_and_english_and_culture_fallback()
    {
        using var zh = AppLocalization.CreateManager(AppLocalization.Chinese);
        using var en = AppLocalization.CreateManager(AppLocalization.English);
        Assert.Equal("设置", zh.T("common.settings"));
        Assert.Equal("Settings", en.T("common.settings"));
        Assert.Equal("“cat” 的搜索结果", zh.T("library.subbar.searchHeading", ("query", "cat")));
        Assert.Equal("Search results for “cat”", en.T("library.subbar.searchHeading", ("query", "cat")));
        Assert.Equal("1 photo", en.Plural("library.grid.photoCount", 1));
        Assert.Equal("2 photos", en.Plural("library.grid.photoCount", 2));
        Assert.Equal("1 张", zh.Plural("library.grid.photoCount", 1));
        Assert.Equal("1.50 KB (1,536 bytes)", en.T("info.file.sizeValue", ("0", "1.50 KB"), ("1", "1,536")));
        Assert.Contains("zh-CN", zh.GetAvailableCultures().Select(c => c.Name));
        Assert.Contains("en", en.GetAvailableCultures().Select(c => c.Name));
    }

    [Fact]
    public void Settings_file_uses_ini_format_and_roundtrips()
    {
        string root = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "ini-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var previousDispatcher = Reactive.CurrentThreadDispatcher;
        var previousForceTheme = PicasaApplication.ForceLightTheme;
        Reactive.CurrentThreadDispatcher = null;
        PicasaApplication.ForceLightTheme = null;
        var store1 = new AppStore();
        var store2 = new AppStore();
        try
        {
            var paths = new TempSettingsAppPaths(Path.Combine(root, "appdata"));
            string exe = Path.Combine(root, "fake-editor.exe");
            string fav = Path.Combine(root, "favorite photo.png");
            File.WriteAllText(exe, "");
            File.WriteAllText(fav, "");
            store1.ConfigureStorage(paths);
            store1.ToggleTheme();
            store1.SetLanguage("en");
            store1.SetIncludeSubfolders(true);
            store1.SetPreviewMaxMegapixels(12);
            store1.ToggleFavorite(MediaItem.FromPath(fav));
            Assert.True(store1.AddExternalApp("Fake Editor", exe, "--open {file}"));

            string settingsFile = Path.Combine(paths.AppData, "settings.ini");
            Assert.True(File.Exists(settingsFile), "settings.ini was not created");
            Assert.False(File.Exists(Path.Combine(paths.AppData, "lists.txt")), "lists.txt should not be created");
            string text = File.ReadAllText(settingsFile);
            Assert.Contains("[General]", text);
            Assert.Contains("theme=light", text);
            Assert.Contains("language=en", text);
            Assert.Contains("includeSubfolders=true", text);
            Assert.Contains("previewMaxMegapixels=12", text);
            Assert.Contains("[Favorites]", text);
            Assert.Contains(fav, text);
            Assert.Contains("[Recent]", text);
            Assert.Contains("[ExternalApps]", text);

            store2.ConfigureStorage(paths);
            Assert.True(store2.IsLightTheme.Peek());
            Assert.Equal("en", store2.Language.Peek());
            Assert.True(store2.IncludeSubfolders.Peek());
            Assert.Equal(12, store2.PreviewMaxMegapixels.Peek());
            Assert.Contains(store2.Favorites.Peek(), p => string.Equals(p, fav, StringComparison.OrdinalIgnoreCase));
            Assert.Single(store2.ExternalApps.Peek());
            Assert.Equal("Fake Editor", store2.ExternalApps.Peek()[0].Name);
            Assert.Equal(exe, store2.ExternalApps.Peek()[0].ExecutablePath);
            Assert.Equal("--open {file}", store2.ExternalApps.Peek()[0].Arguments);
        }
        finally
        {
            store1.Shutdown();
            store2.Shutdown();
            Reactive.CurrentThreadDispatcher = previousDispatcher;
            PicasaApplication.ForceLightTheme = previousForceTheme;
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public void Legacy_lists_txt_is_migrated_to_settings_ini()
    {
        string root = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "ini-migrate-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var previousDispatcher = Reactive.CurrentThreadDispatcher;
        var previousForceTheme = PicasaApplication.ForceLightTheme;
        Reactive.CurrentThreadDispatcher = null;
        PicasaApplication.ForceLightTheme = null;
        var store1 = new AppStore();
        var store2 = new AppStore();
        try
        {
            var paths = new TempSettingsAppPaths(Path.Combine(root, "appdata"));
            string legacy = Path.Combine(paths.AppData, "lists.txt");
            string exe = Path.Combine(root, "legacy.exe");
            File.WriteAllText(exe, "");
            string fav = Path.Combine(root, "fav.jpg");
            string rec = Path.Combine(root, "rec.jpg");
            string b64(string s) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(s));
            File.WriteAllLines(legacy,
            [
                "THEME\tlight",
                "LANGUAGE\ten",
                "SUBFOLDERS\t1",
                "PREVIEW_MAX_MP\t8",
                "FAV\t" + fav,
                "REC\t" + rec,
                "EXTAPP\t" + b64("Legacy Editor") + "\t" + b64(exe) + "\t" + b64("--open {file}"),
            ]);
            store1.ConfigureStorage(paths);
            Assert.True(store1.IsLightTheme.Peek());
            Assert.Equal("en", store1.Language.Peek());
            Assert.True(store1.IncludeSubfolders.Peek());
            Assert.Equal(8, store1.PreviewMaxMegapixels.Peek());
            Assert.Contains(fav, store1.Favorites.Peek());
            Assert.Contains(rec, store1.Recents.Peek());
            Assert.Single(store1.ExternalApps.Peek());
            Assert.Equal("Legacy Editor", store1.ExternalApps.Peek()[0].Name);
            Assert.Equal(exe, store1.ExternalApps.Peek()[0].ExecutablePath);

            string ini = Path.Combine(paths.AppData, "settings.ini");
            Assert.True(File.Exists(ini), "migration did not create settings.ini");
            Assert.False(File.Exists(legacy), "legacy lists.txt should be removed after migration");
            string text = File.ReadAllText(ini);
            Assert.Contains("language=en", text);
            Assert.Contains("previewMaxMegapixels=8", text);
            Assert.Contains(fav, text);

            store2.ConfigureStorage(paths);
            Assert.Equal("en", store2.Language.Peek());
            Assert.Equal(8, store2.PreviewMaxMegapixels.Peek());
            Assert.Contains(fav, store2.Favorites.Peek());
        }
        finally
        {
            store1.Shutdown();
            store2.Shutdown();
            Reactive.CurrentThreadDispatcher = previousDispatcher;
            PicasaApplication.ForceLightTheme = previousForceTheme;
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public void Language_switching_persists_and_updates_store_strings()
    {
        string root = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "language-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var previousDispatcher = Reactive.CurrentThreadDispatcher;
        Reactive.CurrentThreadDispatcher = null;
        var store1 = new AppStore();
        var store2 = new AppStore();
        try
        {
            var paths = new TempSettingsAppPaths(Path.Combine(root, "appdata"));
            store1.ConfigureStorage(paths);
            Assert.Equal("zh-CN", store1.Language.Peek());
            Assert.Equal("设置", store1.Localization.T("common.settings"));
            Assert.Equal("按日期", store1.SortLabel(FolderSort.DateNewest));

            store1.SetLanguage("English");
            Assert.Equal("en", store1.Language.Peek());
            Assert.Equal("Settings", store1.Localization.T("common.settings"));
            Assert.Equal("By date", store1.SortLabel(FolderSort.DateNewest));

            store2.ConfigureStorage(paths);
            Assert.Equal("en", store2.Language.Peek());
            Assert.Equal("Settings", store2.Localization.T("common.settings"));
            store2.SetLanguage(AppLocalization.Chinese);
            Assert.Equal("设置", store2.Localization.T("common.settings"));
            Assert.Equal("按日期", store2.SortLabel(FolderSort.DateNewest));
        }
        finally
        {
            store1.Shutdown();
            store2.Shutdown();
            Reactive.CurrentThreadDispatcher = previousDispatcher;
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public void Language_switch_reactively_updates_library_and_settings_ui()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start();
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("b-photo.jpg")));
        var store = StoreOf(s);
        string previous = store.Language.Peek();
        try
        {
            store.SetLanguage(AppLocalization.Chinese);
            Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("照片查看器") && s.Root.RootElement.TextContent.Contains("按名称")), "Chinese library UI not shown");
            store.SetLanguage(AppLocalization.English);
            Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("Photo viewer")
                && s.Root.RootElement.TextContent.Contains("By name")
                && s.Root.RootElement.TextContent.Contains("Thumbnails")), "English library UI did not update reactively");
            Assert.NotNull(All(s, e => e.HasClass("icon-btn") && e.GetAttribute("data-label") == "Settings").FirstOrDefault());

            store.OpenSettings();
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-overlay") is not null), "settings did not open");
            var navGeneral = ByClass(s, "settings-nav-general");
            Assert.NotNull(navGeneral);
            ClickAt(s, navGeneral!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-language") is not null && s.Root.RootElement.TextContent.Contains("Display language")), "language control did not render in English");
            store.SetLanguage(AppLocalization.Chinese);
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-language") is not null && s.Root.RootElement.TextContent.Contains("界面语言")), "language control did not update back to Chinese");
        }
        finally
        {
            store.SetLanguage(previous);
        }
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Window_icon_assets_decode_at_runtime_sizes()
    {
        using (var large = AppIcon.CreateWindowBitmap(256))
        {
            Assert.Equal(256, large.Width);
            Assert.Equal(256, large.Height);
            Assert.True(large.GetRow(128)[128 * 4 + 3] > 0, "main window icon should not be transparent");
        }
        using (var small = AppIcon.CreateWindowBitmap(64))
        {
            Assert.Equal(64, small.Width);
            Assert.Equal(64, small.Height);
        }
        using (var fallback = AppIcon.CreateWindowBitmap(32))
        {
            Assert.Equal(32, fallback.Width);
            Assert.Equal(32, fallback.Height);
        }
    }

    [Fact]
    public void Preview_cap_is_configurable_and_persists()
    {
        string root = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "preview-cap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var previousDispatcher = Reactive.CurrentThreadDispatcher;
        Reactive.CurrentThreadDispatcher = null;
        var store1 = new AppStore();
        var store2 = new AppStore();
        try
        {
            var paths = new TempSettingsAppPaths(Path.Combine(root, "appdata"));
            store1.ConfigureStorage(paths);
            Assert.Equal(0, store1.PreviewMaxMegapixels.Peek());
            Assert.Equal(AppLimits.PreviewPixels, store1.EffectivePreviewPixels);
            Assert.Equal(AppLimits.DisplayPixels, store1.EffectiveDisplayPixels);

            store1.SetPreviewMaxMegapixels(12);
            Assert.Equal(12, store1.PreviewMaxMegapixels.Peek());
            Assert.Equal(12_000_000, store1.EffectivePreviewPixels);
            Assert.Equal(Math.Max(AppLimits.DisplayPixels, 12_000_000), store1.EffectiveDisplayPixels);

            store2.ConfigureStorage(paths);
            Assert.Equal(12, store2.PreviewMaxMegapixels.Peek());
            Assert.Equal(12_000_000, store2.EffectivePreviewPixels);
            store2.SetPreviewMaxMegapixels(0);
            Assert.Equal(AppLimits.PreviewPixels, store2.EffectivePreviewPixels);

            var stage = new StageController();
            Assert.Equal(2_000_000, stage.PreviewDecodeBudget(2_000_000));
            Assert.Equal(1_500_000, stage.PreviewDecodeBudget(500_000));
            Assert.Equal(2_800_000, stage.PreviewDecodeBudget(12_000_000));
        }
        finally
        {
            store1.Shutdown();
            store2.Shutdown();
            Reactive.CurrentThreadDispatcher = previousDispatcher;
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task Lazy_inspection_populates_visible_entry_on_demand()
    {
        var previousDispatcher = Reactive.CurrentThreadDispatcher;
        Reactive.CurrentThreadDispatcher = null;
        var store = new AppStore();
        try
        {
            var item = MediaItem.FromPath(Path.Combine(TestFiles.SampleDirectory, "a-gradient.png"));
            store.Entries.Value = [new MediaEntry(item, null, ExifInfo.Empty, null)];
            Assert.False(store.Entries.Peek()[0].IsInspected);
            store.RequestInspect(item);
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 5000)
            {
                store.DrainPosted();
                if (store.Entries.Peek()[0].IsInspected) break;
                await System.Threading.Tasks.Task.Delay(20);
            }
            Assert.True(store.Entries.Peek()[0].IsInspected, "lazy inspection did not complete");
            Assert.Equal("png", store.Entries.Peek()[0].Header?.FormatId);
            Assert.Equal(320, store.Entries.Peek()[0].Header?.Width);
        }
        finally
        {
            store.Shutdown();
            Reactive.CurrentThreadDispatcher = previousDispatcher;
        }
    }

    [Fact]
    public void Visible_grid_entries_are_lazily_inspected()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start();
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("b-photo.jpg")));
        var store = StoreOf(s);
        Assert.True(PumpUntil(s, () => store.Entries.Peek().Any(e => e.Item.Name == "b-photo.jpg" && e.IsInspected && e.Header?.FormatId == "jpeg"), 12000),
            "visible grid cells did not request lazy header inspection");
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Opening_file_loads_siblings_and_opens_selected_image()
    {
        string dir = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "open-file-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string target = Path.Combine(dir, "a-older.png");
        string sibling = Path.Combine(dir, "b-newer.jpg");
        File.Copy(Path.Combine(TestFiles.SampleDirectory, "a-gradient.png"), target);
        File.Copy(Path.Combine(TestFiles.SampleDirectory, "b-photo.jpg"), sibling);
        File.SetLastWriteTimeUtc(target, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(sibling, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        try
        {
            PicasaApplication.StartupArgument = target;
            PicasaApplication.AutoOpenIndex = -1;
            PicasaApplication.AutoOpenInfo = false;
            using var s = Start();
            var store = StoreOf(s);
            Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "a-older.png", 12000),
                "startup file did not open in viewer: " + ByClass(s, "file-title")?.TextContent);
            Assert.True(PumpUntil(s, () => store.Entries.Peek().Count == 2, 12000), "sibling folder scan did not complete");
            Assert.Equal(LibrarySource.Folder, store.Source.Peek());
            Assert.Equal(0, store.ActiveIndex.Peek());
            Assert.Equal(target, store.ActiveItem()?.FilePath);
            store.Next();
            Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "b-newer.jpg", 12000), "sibling image was not browsable");
            Assert.True(PumpUntil(s, () => ByClass(s, "stage-loading") is null, 12000));
            Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task Opening_middle_file_stays_selected_after_incremental_folder_fill()
    {
        string root = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "open-middle-" + Guid.NewGuid().ToString("N"));
        string dir = Path.Combine(root, "album");
        Directory.CreateDirectory(dir);
        string source = Path.Combine(TestFiles.SampleDirectory, "a-gradient.png");
        for (int i = 1; i <= 600; i++)
            File.Copy(source, Path.Combine(dir, $"frame{i:0000}.png"));
        string target = Path.Combine(dir, "frame0300.png");

        var previousDispatcher = Reactive.CurrentThreadDispatcher;
        var previousForceTheme = PicasaApplication.ForceLightTheme;
        int previousAutoOpen = PicasaApplication.AutoOpenIndex;
        Reactive.CurrentThreadDispatcher = null;
        PicasaApplication.ForceLightTheme = null;
        PicasaApplication.AutoOpenIndex = -1;
        var store = new AppStore();
        try
        {
            store.ConfigureStorage(new TempSettingsAppPaths(Path.Combine(root, "appdata")));
            await store.OpenSingleFileAsync(target);
            Assert.True(store.Entries.Peek().Count == 1 && store.ActiveItem()?.FilePath == target,
                "opening a single file should show the requested image before scanning siblings");
            Assert.Equal(AppScreen.Viewer, store.Screen.Peek());
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 15000)
            {
                store.DrainPosted();
                if (store.Entries.Peek().Count == 600 && store.Phase.Peek() == DocumentPhase.Ready) break;
                await System.Threading.Tasks.Task.Delay(10);
            }
            Assert.Equal(600, store.Entries.Peek().Count);
            Assert.Equal(AppScreen.Viewer, store.Screen.Peek());
            Assert.Equal(299, store.ActiveIndex.Peek());
            Assert.Equal(target, store.ActiveItem()?.FilePath);
            Assert.Equal("frame0001.png", store.Entries.Peek()[0].Item.Name);
            Assert.Equal("frame0300.png", store.Entries.Peek()[299].Item.Name);
            Assert.Equal("frame0600.png", store.Entries.Peek()[599].Item.Name);
        }
        finally
        {
            store.Shutdown();
            Reactive.CurrentThreadDispatcher = previousDispatcher;
            PicasaApplication.ForceLightTheme = previousForceTheme;
            PicasaApplication.AutoOpenIndex = previousAutoOpen;
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public void Settings_page_toggles_subfolder_browsing()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start();
        var store = StoreOf(s);
        bool initial = store.IncludeSubfolders.Peek();
        try
        {
            Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("b-photo.jpg")));
            var settingsBtn = All(s, e => e.HasClass("icon-btn") && e.GetAttribute("data-label") == "设置").FirstOrDefault();
            Assert.NotNull(settingsBtn);
            ClickAt(s, settingsBtn!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-overlay") is not null), "settings page did not open");
            var navBrowsing = ByClass(s, "settings-nav-browsing");
            Assert.NotNull(navBrowsing);
            ClickAt(s, navBrowsing!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => ByClass(s, "settings-subfolders-switch") is not null), "browsing section did not show subfolder switch");
            Assert.NotNull(ByClass(s, "settings-preview-cap"));
            var toggle = ByClass(s, "settings-subfolders-switch")!;
            ClickAt(s, toggle.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => store.IncludeSubfolders.Peek() == !initial), "subfolder switch did not toggle");
        }
        finally
        {
            if (store.IncludeSubfolders.Peek() != initial) store.SetIncludeSubfolders(initial);
        }
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Viewer_extract_qr_button_shows_payload_and_copies_it()
    {
        const string payload = "https://example.com/qr-test?id=42";
        string dir = TestFiles.CreateQrDirectory(payload);
        try
        {
            PicasaApplication.StartupArgument = Path.Combine(dir, "qr-code.png");
            PicasaApplication.AutoOpenIndex = -1;
            PicasaApplication.AutoOpenInfo = false;
            using var s = Start();
            Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "file-title")?.TextContent == "qr-code.png", 12000),
                "QR sample did not open in viewer");
            Assert.True(PumpUntil(s, () => ByClass(s, "stage-loading") is null, 12000));
            var store = StoreOf(s);
            var button = ByClass(s, "extract-qr-btn");
            Assert.NotNull(button);
            ClickAt(s, button!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => ByClass(s, "qr-dialog") is not null, 4000), "QR dialog did not open");
            Assert.True(PumpUntil(s, () => store.QrExtraction.Peek()?.Phase == QrExtractionPhase.Found, 12000),
                "QR extraction did not finish: " + store.QrExtraction.Peek()?.Phase + " " + store.QrExtraction.Peek()?.Error);
            Assert.Equal(payload, store.QrExtraction.Peek()!.Values[0]);
            Assert.True(PumpUntil(s, () => ByClass(s, "qr-result-text")?.TextContent.Contains(payload) == true, 4000), "QR payload was not shown");
            Assert.NotNull(ByClass(s, "qr-open-btn"));
            var copy = ByClass(s, "qr-copy-btn");
            Assert.NotNull(copy);
            ClickAt(s, copy!.GetBoundingClientRect().Center);
            Assert.True(PumpUntil(s, () => s.Platform.HeadlessClipboard.Text == payload, 4000),
                "QR payload was not copied: " + s.Platform.HeadlessClipboard.Text);
            s.Window.TypeKey(PhysicalKey.Escape);
            Pump(s, 2);
            Assert.Null(ByClass(s, "qr-dialog"));
            Assert.Null(store.QrExtraction.Peek());
            Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void Context_menu_extract_qr_reports_when_image_has_no_code()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = -1;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start();
        var store = StoreOf(s);
        Assert.True(PumpUntil(s, () => s.Root.RootElement.TextContent.Contains("b-photo.jpg")));
        var tile = All(s, e => e.HasClass("tile") && e.TextContent.Contains("b-photo.jpg")).FirstOrDefault();
        Assert.NotNull(tile);
        ClickAt(s, tile!.GetBoundingClientRect().Center, PointerButtons.Right);
        Assert.True(PumpUntil(s, () => ByClass(s, "context-menu") is not null), "context menu did not open");
        var entry = All(s, e => e.HasClass("ctx-item") && e.GetAttribute("data-action") == "extract-qr").FirstOrDefault();
        Assert.NotNull(entry);
        ClickAt(s, entry!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "qr-empty") is not null, 12000),
            "empty QR state did not appear: " + store.QrExtraction.Peek()?.Phase);
        Assert.Equal(QrExtractionPhase.NotFound, store.QrExtraction.Peek()!.Phase);
        Assert.Null(ByClass(s, "context-menu"));
        var close = ByClass(s, "qr-close-btn");
        Assert.NotNull(close);
        ClickAt(s, close!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "qr-dialog") is null), "QR dialog did not close");

        // Ctrl+Shift+Q is the keyboard entry point for the selected/active image.
        s.Window.TypeKey(PhysicalKey.KeyQ, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.True(PumpUntil(s, () => ByClass(s, "qr-dialog") is not null, 4000), "QR shortcut did not open the dialog");
        Assert.True(PumpUntil(s, () => ByClass(s, "qr-empty") is not null, 12000));
        s.Window.TypeKey(PhysicalKey.Escape);
        Pump(s, 2);
        Assert.Null(ByClass(s, "qr-dialog"));
        Assert.True(s.Diagnostics.Count == 0, string.Join("\n", s.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Qr_link_detection_only_allows_http_and_https()
    {
        Assert.True(AppStore.TryGetQrLink("https://example.com/a?b=1", out var https));
        Assert.Equal("https://example.com/a?b=1", https.AbsoluteUri);
        Assert.True(AppStore.TryGetQrLink(" http://example.com/path ", out var http));
        Assert.Equal("http://example.com/path", http.AbsoluteUri);
        Assert.False(AppStore.TryGetQrLink("javascript:alert(1)", out _));
        Assert.False(AppStore.TryGetQrLink("file:///C:/Windows/win.ini", out _));
        Assert.False(AppStore.TryGetQrLink("not a url", out _));
        Assert.False(AppStore.TryGetQrLink("", out _));
    }

    [Fact]
    public async System.Threading.Tasks.Task Default_library_order_matches_explorer_natural_file_name_order()
    {
        string root = Path.Combine(Path.GetTempPath(), "picasa-awa-tests", "explorer-sort-" + Guid.NewGuid().ToString("N"));
        string folder = Path.Combine(root, "album");
        Directory.CreateDirectory(folder);
        string source = Path.Combine(TestFiles.SampleDirectory, "b-photo.jpg");
        foreach (string name in new[] { "photo10.jpg", "photo2.jpg", "photo1.jpg", "photo3.jpg", "photo02.jpg" })
            File.Copy(source, Path.Combine(folder, name));

        var previousDispatcher = Reactive.CurrentThreadDispatcher;
        int previousAutoOpen = PicasaApplication.AutoOpenIndex;
        Reactive.CurrentThreadDispatcher = null;
        PicasaApplication.AutoOpenIndex = -1;
        var store = new AppStore();
        try
        {
            store.ConfigureStorage(new TempSettingsAppPaths(Path.Combine(root, "appdata")));
            await store.LoadFolderAsync(folder);
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 8000)
            {
                store.DrainPosted();
                if (!store.IsBusy.Peek() && store.Entries.Peek().Count == 5) break;
                await System.Threading.Tasks.Task.Delay(20);
            }
            Assert.Equal(FolderSort.Name, store.Sort.Peek());
            Assert.Equal("按名称", store.SortLabel(store.Sort.Peek()));
            Assert.Equal(
                new[] { "photo1.jpg", "photo02.jpg", "photo2.jpg", "photo3.jpg", "photo10.jpg" },
                store.Entries.Peek().Select(e => e.Item.Name).ToArray());
        }
        finally
        {
            store.Shutdown();
            Reactive.CurrentThreadDispatcher = previousDispatcher;
            PicasaApplication.AutoOpenIndex = previousAutoOpen;
            try { Directory.Delete(root, true); } catch { }
        }
    }
}
