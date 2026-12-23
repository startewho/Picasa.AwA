using AwAUI.UI;

namespace Picasa.AwA.App;

internal sealed class ToastOverlay : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        var text = store.ToastText.Value;
        if (string.IsNullOrEmpty(text)) return new Fragment();
        return new Div
        {
            Class = "toast-layer",
            Children = [new Div { Class = "toast", Children = [new Text(text)] }],
        };
    }
}
