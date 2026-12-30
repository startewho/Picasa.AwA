using System;
using AwA.Arc;
using AwAUI.Localization;
using AwAUI.Platform;
using AwAUI.UI;

namespace Picasa.AwA.App;

public sealed class PicasaShell : Component
{
    private readonly AppStore _store = new();
    private readonly Ref<Element> _rootRef = new();
    private IBackButtonService? _backButton;
    private bool _started;
    private bool _storageConfigured;
    private bool _mounted;

    internal AppStore Store => _store;
    internal static AppStore? ActiveStore { get; private set; }

    protected override string? GlobalStyleSheet => AppStyles.Css;

    public PicasaShell()
    {
        // Start storage/settings loading and the initial folder/file scan before AwAUI constructs the window and
        // renders the first frame, so I/O and decoding overlap window creation instead of starting in OnMount.
        if (Application.Current is not { } app) return;
        try
        {
            _store.ConfigureStorage(app.Platform.Paths);
            _storageConfigured = true;
        }
        catch
        {
            return;
        }
        StartInitialLoad();
    }

    private void StartInitialLoad()
    {
        if (_started) return;
        _started = true;
        _ = _store.LoadInitialAsync(PicasaApplication.StartupArgument);
    }

    protected override void OnMount()
    {
        base.OnMount();
        _mounted = true;
        ActiveStore = _store;
        _backButton = Platform.Get<IBackButtonService>();
        if (_backButton is not null) _backButton.BackRequested += OnPlatformBackRequested;
        _rootRef.Current?.Focus();
        var root = Root;
        if (root is not null) ArcTheme.Attach(root);
        if (!_storageConfigured)
        {
            try { _store.ConfigureStorage(Platform.Paths); }
            catch { _store.ApplyTheme(PicasaApplication.ForceLightTheme ?? false); }
            _storageConfigured = true;
        }
        StartInitialLoad();
        if (root?.Host?.Dispatcher is { } dispatcher)
        {
            _store.SetPostWake(() => dispatcher.Post(() =>
            {
                if (_mounted) _store.DrainPosted();
            }));
        }
        // Apply work that completed during window/host construction before the first visible frame.
        _store.DrainPosted();
        if (root is not null) SchedulePostDrain();
        if (PicasaApplication.SmokeTestExitDelayMs is { } delay && HostWindow is { } window)
        {
            Root?.Clock?.Schedule(TimeSpan.FromMilliseconds(Math.Max(100, delay)), () =>
            {
                try { window.Close(); } catch { }
            });
        }
        if (PicasaApplication.SmokeTestOpenSettings)
        {
            Root?.Clock?.Schedule(TimeSpan.FromMilliseconds(250), () =>
            {
                if (_mounted) _store.OpenSettings();
            });
        }
        if (PicasaApplication.AutoExtractQr)
        {
            PicasaApplication.AutoExtractQr = false;
            Root?.Clock?.Schedule(TimeSpan.FromMilliseconds(300), () =>
            {
                if (_mounted) _store.ExtractQrCode();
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
            _store.TickSlideshow(clock.Now);
            SchedulePostDrain();
        });
    }

    protected override void OnUnmount()
    {
        _mounted = false;
        _store.SetPostWake(null);
        if (_backButton is not null)
        {
            _backButton.BackRequested -= OnPlatformBackRequested;
            _backButton = null;
        }
        _store.Shutdown();
        if (ReferenceEquals(ActiveStore, _store)) ActiveStore = null;
        base.OnUnmount();
    }

    private void OnPlatformBackRequested()
    {
        if (!_mounted) return;
        if (_store.SettingsOpen.Peek())
        {
            _store.CloseSettings();
            return;
        }
        if (_store.QrExtraction.Peek() is not null)
        {
            _store.CloseQrExtraction();
            return;
        }
        if (_store.ContextMenu.Peek() is not null)
        {
            _rootRef.Current?.Focus();
            _store.CloseContextMenu();
            return;
        }
        if (_store.IsSlideshowActive.Peek())
        {
            _store.StopSlideshow();
            return;
        }
        if (_store.Screen.Peek() == AppScreen.Viewer)
        {
            if (_store.InfoOpen.Peek()) _store.InfoOpen.Value = false;
            else if (_store.SidebarOpen.Peek()) _store.SidebarOpen.Value = false;
            else _store.GoLibrary();
            return;
        }
        if (_store.SidebarOpen.Peek())
        {
            _store.SidebarOpen.Value = false;
            return;
        }
        if (AndroidHostBridge.MinimizeRequested is { } minimize && minimize()) return;
        HostWindow?.Close();
    }

    protected override Node Build()
    {
        var screen = _store.Screen.Value;
        bool light = _store.IsLightTheme.Value;
        bool settingsOpen = _store.SettingsOpen.Value;
        bool qrOpen = _store.QrExtraction.Value is not null;
        UseEffect(() =>
        {
            if (HostWindow is { } window) window.Theme = light ? WindowTheme.Light : WindowTheme.Dark;
            return (Action?)null;
        }, light);
        UseEffect(() =>
        {
            if (!settingsOpen && _rootRef.Current is { } appRoot) appRoot.Focus();
            return (Action?)null;
        }, settingsOpen);
        UseEffect(() =>
        {
            if (!qrOpen && _rootRef.Current is { } appRoot) appRoot.Focus();
            return (Action?)null;
        }, qrOpen);
        UseEffect(() =>
        {
            // Keep keyboard shortcuts working when the previous focus target was removed (e.g. returning from viewer).
            if (_rootRef.Current is { } root && (Root?.FocusManager.FocusedElement is null || !Root.FocusManager.FocusedElement.IsAttached))
                root.Focus();
            return (Action?)null;
        }, screen);
        Node content = screen == AppScreen.Viewer ? new ViewerBody() : new LibraryView();
        return Provide(_store, new LocalizationProvider
        {
            Manager = _store.Localization,
            Child = new Div
            {
                Ref = _rootRef,
                Class = ClassValue.Cx("picasa-app", ("theme-light", light)),
                TabIndex = 0,
                OnKeyDown = OnRootKeyDown,
                OnPointerDown = OnRootPointerDown,
                OnDragEnter = OnRootDragEnter,
                OnDragOver = OnRootDragOver,
                OnDragLeave = OnRootDragLeave,
                OnDrop = OnRootDrop,
                Children =
                [
                    content,
                    new ToastOverlay(),
                    new DragDropOverlay(),
                    new ContextMenuOverlay(),
                    new SettingsOverlay(),
                    new QrOverlay(),
                ],
            },
        });
    }

    private void OnRootPointerDown(PointerEvent e)
    {
        // Desktop mouse back button (X1). Close transient UI first, then return from the viewer to the library.
        if ((e.Button & PointerButtons.X1) == 0) return;
        e.PreventDefault();
        e.StopPropagation();
        if (_store.SettingsOpen.Peek())
        {
            _store.CloseSettings();
            return;
        }
        if (_store.QrExtraction.Peek() is not null)
        {
            _store.CloseQrExtraction();
            return;
        }
        if (_store.ContextMenu.Peek() is not null)
        {
            _rootRef.Current?.Focus();
            _store.CloseContextMenu();
            return;
        }
        if (_store.IsSlideshowActive.Peek())
        {
            _store.StopSlideshow();
            return;
        }
        if (_store.Screen.Peek() == AppScreen.Viewer)
        {
            _store.GoLibrary();
            return;
        }
        if (_store.SidebarOpen.Peek()) _store.SidebarOpen.Value = false;
    }

    private static DragDropEffects PickDropEffect(DragDropEffects allowed, DataTransfer data)
    {
        if ((allowed & DragDropEffects.Copy) != 0) return DragDropEffects.Copy;
        if ((allowed & DragDropEffects.Link) != 0) return DragDropEffects.Link;
        if ((allowed & DragDropEffects.Move) != 0) return DragDropEffects.Move;
        // Synthetic HTML5 DataTransfer objects can report effectAllowed = none even when file items are present.
        if (OperatingSystem.IsBrowser() && AppStore.CanAcceptDrop(data)) return DragDropEffects.Copy;
        return DragDropEffects.None;
    }

    private void OnRootDragEnter(DragEvent e)
    {
        if (!AppStore.CanAcceptDrop(e.Data)) return;
        var effect = PickDropEffect(e.AllowedEffects, e.Data);
        if (effect == DragDropEffects.None) return;
        e.Effect = effect;
        e.PreventDefault();
        _store.SetDragOver(true);
    }

    private void OnRootDragOver(DragEvent e)
    {
        if (!AppStore.CanAcceptDrop(e.Data)) return;
        var effect = PickDropEffect(e.AllowedEffects, e.Data);
        if (effect == DragDropEffects.None) return;
        e.Effect = effect;
        e.PreventDefault();
        _store.SetDragOver(true);
    }

    private void OnRootDragLeave(DragEvent e)
    {
        _store.SetDragOver(false);
    }

    private void OnRootDrop(DragEvent e)
    {
        _store.SetDragOver(false);
        var effect = PickDropEffect(e.AllowedEffects, e.Data);
        if (effect == DragDropEffects.None) return;
        e.Effect = effect;
        e.PreventDefault();
        _store.HandleDrop(e.Data);
    }

    private void OnRootKeyDown(KeyEvent e)
    {
        if (e.IsComposing) return;
        bool inText = e.Target is InputElement;
        var screen = _store.Screen.Peek();

        if (_store.SettingsOpen.Peek())
        {
            if (e.Key == "Escape")
            {
                _store.CloseSettings();
                e.PreventDefault();
            }
            return;
        }

        if (_store.QrExtraction.Peek() is not null)
        {
            if (e.Key == "Escape")
            {
                _store.CloseQrExtraction();
                e.PreventDefault();
            }
            return;
        }

        if (_store.ContextMenu.Peek() is not null)
        {
            if (e.Key == "Escape")
            {
                _rootRef.Current?.Focus();
                _store.CloseContextMenu();
                e.PreventDefault();
            }
            return;
        }

        if (e.Key == "Escape")
        {
            if (_store.IsSlideshowActive.Peek())
            {
                _store.StopSlideshow();
            }
            else if (screen == AppScreen.Viewer)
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
            else if (string.Equals(e.Key, "c", StringComparison.OrdinalIgnoreCase))
            {
                _store.CopyImageAsync(Platform);
                e.PreventDefault();
            }
            else if ((e.Modifiers & KeyModifiers.Shift) != 0 && e.PhysicalKey == PhysicalKey.KeyQ)
            {
                _store.ExtractQrCode();
                e.PreventDefault();
            }
            return;
        }
        if (e.Key is "Delete" or "Del")
        {
            _store.DeleteCurrentOrSelected();
            e.PreventDefault();
            return;
        }
        if (e.Key is "F5")
        {
            if (_store.IsSlideshowActive.Peek()) _store.StopSlideshow();
            else _store.StartSlideshow();
            e.PreventDefault();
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
                if (_store.IsSlideshowActive.Peek()) _store.ToggleSlideshowPause();
                else _store.ToggleAnimationPlayback();
                e.PreventDefault();
                break;
            case "f":
            case "F":
                _store.FilmstripOpen.Value = !_store.FilmstripOpen.Peek();
                e.PreventDefault();
                break;
            case "i":
            case "I":
                _store.ToggleInfo();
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
