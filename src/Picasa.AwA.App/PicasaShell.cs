using System;
using AwA.Arc;
using AwAUI.Platform;
using AwAUI.UI;

namespace Picasa.AwA.App;

public sealed class PicasaShell : Component
{
    private readonly AppStore _store = new();
    private bool _started;
    private bool _mounted;

    protected override string? GlobalStyleSheet => AppStyles.Css;

    protected override void OnMount()
    {
        base.OnMount();
        _mounted = true;
        var root = Root;
        if (root is not null)
        {
            ArcTheme.Attach(root);
            SchedulePostDrain();
        }
        try { _store.ConfigureStorage(Platform.Paths); }
        catch { _store.ApplyTheme(PicasaApplication.ForceLightTheme ?? false); }
        if (!_started)
        {
            _started = true;
            _ = _store.LoadInitialAsync(PicasaApplication.StartupArgument);
        }
        if (PicasaApplication.SmokeTestExitDelayMs is { } delay && HostWindow is { } window)
        {
            Root?.Clock?.Schedule(TimeSpan.FromMilliseconds(Math.Max(100, delay)), () =>
            {
                try { window.Close(); } catch { }
            });
        }
    }

    /// <summary>
    /// Clock-driven UI pump for background decode results. The clock callback is registered from the UI thread and
    /// reschedules itself; worker threads only enqueue into a ConcurrentQueue, so ManualUIClock in headless runs is
    /// never mutated from background threads.
    /// </summary>
    private void SchedulePostDrain()
    {
        if (!_mounted || Root?.Clock is not { } clock) return;
        clock.Schedule(TimeSpan.FromMilliseconds(8), () =>
        {
            if (!_mounted) return;
            _store.DrainPosted();
            SchedulePostDrain();
        });
    }

    protected override void OnUnmount()
    {
        _mounted = false;
        _store.Shutdown();
        base.OnUnmount();
    }

    protected override Node Build()
    {
        var screen = _store.Screen.Value;
        bool light = _store.IsLightTheme.Value;
        UseEffect(() =>
        {
            if (HostWindow is { } window) window.Theme = light ? WindowTheme.Light : WindowTheme.Dark;
            return (Action?)null;
        }, light);
        Node content = screen == AppScreen.Viewer ? new ViewerBody() : new LibraryView();
        return Provide(_store, new Div
        {
            Class = ClassValue.Cx("picasa-app", ("theme-light", light)),
            TabIndex = 0,
            OnKeyDown = OnRootKeyDown,
            Children =
            [
                content,
                new ToastOverlay(),
            ],
        });
    }

    private void OnRootKeyDown(KeyEvent e)
    {
        if (e.IsComposing) return;
        bool inText = e.Target is InputElement;
        var screen = _store.Screen.Peek();
        if (e.Key == "Escape")
        {
            if (screen == AppScreen.Viewer)
            {
                if (_store.InfoOpen.Peek()) _store.InfoOpen.Value = false;
                else if (_store.SidebarOpen.Peek()) _store.SidebarOpen.Value = false;
                else _store.GoLibrary();
            }
            else if (_store.SidebarOpen.Peek())
            {
                _store.SidebarOpen.Value = false;
            }
            else
            {
                return;
            }
            e.PreventDefault();
            return;
        }
        if (inText) return;
        if (e.HasPrimaryModifier)
        {
            if (string.Equals(e.Key, "o", StringComparison.OrdinalIgnoreCase))
            {
                _ = _store.OpenFolderPickerAsync(Platform);
                e.PreventDefault();
            }
            return;
        }
        if (screen == AppScreen.Library)
        {
            if (e.Key == "Enter")
            {
                int idx = FindSelectedIndex();
                if (idx >= 0) _store.EnterViewer(idx);
                e.PreventDefault();
            }
            return;
        }
        switch (e.Key)
        {
            case "ArrowLeft":
                _store.Previous();
                e.PreventDefault();
                break;
            case "ArrowRight":
                _store.Next();
                e.PreventDefault();
                break;
            case "Home":
                _store.GoFirst();
                e.PreventDefault();
                break;
            case "End":
                _store.GoLast();
                e.PreventDefault();
                break;
            case "0":
                _store.Stage.Fit();
                e.PreventDefault();
                break;
            case "1":
                _store.Stage.ActualSize();
                e.PreventDefault();
                break;
            case "+":
            case "=":
                _store.Stage.ZoomBy(1.25);
                e.PreventDefault();
                break;
            case "-":
            case "_":
                _store.Stage.ZoomBy(0.8);
                e.PreventDefault();
                break;
            case " ":
            case "Space":
            case "Spacebar":
                _store.ToggleAnimationPlayback();
                e.PreventDefault();
                break;
            case "f":
            case "F":
                _store.FilmstripOpen.Value = !_store.FilmstripOpen.Peek();
                e.PreventDefault();
                break;
            case "i":
            case "I":
                _store.InfoOpen.Value = !_store.InfoOpen.Peek();
                e.PreventDefault();
                break;
        }
    }

    private int FindSelectedIndex()
    {
        var id = _store.SelectedId.Peek();
        var entries = _store.Entries.Peek();
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].Item.Id == id) return i;
        return -1;
    }
}
