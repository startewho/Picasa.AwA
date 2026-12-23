using System;
using AwA.Arc;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

internal sealed class ZoomIndicator : Component
{
    private readonly State<string> _text = new("适应");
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
        var pct = DisplayFormatting.ZoomPercentText(percent);
        var next = isFit ? "适应 " + pct : pct;
        if (_text.Value != next) _text.Value = next;
    }

    protected override Node Build()
    {
        _store = Use<AppStore>();
        var chip = new Div
        {
            Class = "zoom-chip",
            Role = Role.Button,
            TabIndex = 0,
            AriaLabel = "切换适应窗口或实际像素",
            OnClick = _ =>
            {
                var stage = _store?.Stage;
                if (stage is null) return;
                if (stage.ViewportWidth > 0 && stage.ViewportHeight > 0) stage.ToggleFitActual(stage.ViewportWidth / 2.0, stage.ViewportHeight / 2.0);
                else stage.Fit();
            },
            Children = [new Text(_text.Value)],
        };
        return new Tooltip { Content = "点击切换 适应窗口 / 100%（双击舞台也可切换）", Children = [chip] };
    }
}
