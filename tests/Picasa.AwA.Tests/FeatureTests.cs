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
        Assert.Contains("e-pages.tiff", initialSlide);
        Assert.True(PumpUntil(s, () => (ByClass(s, "slideshow-name")?.TextContent ?? "").Contains("d-orbit.gif"), 12000), "slideshow did not advance: " + ByClass(s, "slideshow-name")?.TextContent);
        // Pause stops advancing.
        var pauseBtn = All(s, e => e.HasClass("icon-btn") && e.GetAttribute("data-label") == "暂停幻灯片").FirstOrDefault();
        Assert.NotNull(pauseBtn);
        ClickAt(s, pauseBtn!.GetBoundingClientRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "slideshow-overlay")!.TextContent.Contains("已暂停")));
        string paused = ByClass(s, "slideshow-name")?.TextContent ?? "";
        Pump(s, 90);
        Assert.Equal(paused, ByClass(s, "slideshow-name")?.TextContent);
        Assert.Contains("d-orbit.gif", paused);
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
        PicasaApplication.AutoOpenIndex = 4;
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
        PicasaApplication.AutoOpenIndex = 4;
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
        PicasaApplication.AutoOpenIndex = 4;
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
        Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "a-gradient.png", 12000), "swipe left did not open next image: " + ByClass(s, "file-title")?.TextContent);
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
        ClickAt(s, tile!.GetBoundingRect().Center);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "file-title")?.TextContent == "b-photo.jpg", 12000), "single click did not open viewer");
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-loading") is null, 12000));

        var store = StoreOf(s);
        _ = store.LoadFolderAsync(TestFiles.SampleDirectory, enterFirst: true);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "file-title")?.TextContent == "f-scan.pgm", 12000), "folder load with enterFirst did not browse first image: " + ByClass(s, "file-title")?.TextContent);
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

    [Fact]
    public void Desktop_mouse_back_button_returns_from_viewer_to_library()
    {
        PicasaApplication.StartupArgument = TestFiles.SampleDirectory;
        PicasaApplication.AutoOpenIndex = 4;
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
        PicasaApplication.AutoOpenIndex = 4;
        PicasaApplication.AutoOpenInfo = false;
        using var s = Start(1100, 760);
        Assert.True(PumpUntil(s, () => ByClass(s, "stage-surface") is not null && ByClass(s, "stage-loading") is null, 12000));
        var store = StoreOf(s);
        var stage = store.Stage;
        Assert.True(PumpUntil(s, () => !stage.IsTransitionActive, 5000));
        var rect = ByClass(s, "stage-surface")!.GetBoundingRect();
        // Click well above the center arrow button: the whole vertical side strip must navigate.
        ClickAt(s, new Point(rect.Left + 20f, rect.Top + 60f));
        Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "c-web.webp", 12000), "left side zone did not open previous image: " + ByClass(s, "file-title")?.TextContent);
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
        PicasaApplication.AutoOpenIndex = 4;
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
        Assert.True(PumpUntil(s, () => ByClass(s, "file-title")?.TextContent == "a-gradient.png" && stage.IsTransitionActive, 12000), "next image did not start its switch animation");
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
}
