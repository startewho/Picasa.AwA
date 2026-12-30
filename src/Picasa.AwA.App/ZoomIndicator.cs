using System;
using AwA.Arc;
using AwAUI.Localization;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

internal sealed class ZoomIndicator : Component
{
    private readonly State<int> _zoomTick = new(0);
    private AppStore? _store;
    private StageController? _stage;

    protected override void OnMount()
    {
        base.OnMount();
        _stage = _store?.Stage;
        if (_stage is not null)
        {
            _stage.ZoomChanged += OnZoomChanged;
            Update(_stage.ZoomPercent, _stage.IsFitMode);
        }
    }

    protected override void OnUnmount()
    {
        if (_stage is not null) _stage.ZoomChanged -= OnZoomChanged;
        _stage = null;
        base.OnUnmount();
    }

    private void OnZoomChanged(double percent, bool isFit)
    {
        Update(percent, isFit);
    }

    private void Update(double percent, bool isFit)
    {
        _zoomTick.Value++;
    }

    protected override Node Build()
    {
        _store = Use<AppStore>();
        _ = _zoomTick.Value;
        var stage = _store.Stage;
        var pct = DisplayFormatting.ZoomPercentText(stage.ZoomPercent);
        string label = stage.IsFitMode ? this.T("viewer.zoom.fit") + " " + pct : pct;
        var chip = new Div
        {
            Class = "zoom-chip",
            Role = Role.Button,
            TabIndex = 0,
            AriaLabel = this.T("viewer.zoom.aria"),
            OnClick = _ =>
            {
                var target = _store?.Stage;
                if (target is null) return;
                if (target.ViewportWidth > 0 && target.ViewportHeight > 0) target.ToggleFitActual(target.ViewportWidth / 2.0, target.ViewportHeight / 2.0);
                else target.Fit();
            },
            Children = [new Text(label)],
        };
        return new Tooltip { Content = this.T("viewer.zoom.tooltip"), Children = [chip] };
    }
}
