using AwA.Arc;
using AwAUI.Localization;
using AwAUI.UI;

namespace Picasa.AwA.App;

internal sealed class DragDropOverlay : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        if (!store.IsDragOver.Value) return new Fragment();
        return new Div
        {
            Class = "drop-overlay",
            Children =
            [
                new Div
                {
                    Class = "drop-card",
                    Children =
                    [
                        new Div { Class = "drop-icon", Children = [new Icon(ArcIcons.Image) { Size = "30px" }] },
                        new Text(this.T("drop.release")) { Class = "drop-title" },
                        new Text(this.T("drop.desc")) { Class = "drop-desc" },
                    ],
                },
            ],
        };
    }
}
