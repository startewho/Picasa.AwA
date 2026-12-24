using System.Threading.Tasks;
using AwAUI.Browser;
using Picasa.AwA.App;

namespace Picasa.AwA.Browser;

public static class Program
{
    public static Task<int> Main(string[] args)
    {
        // Folder picking uses <input webkitdirectory> (AwAUI's browser StorageProvider has no folder picker).
        BrowserFileBridge.PickFolderAsync = BrowserFolderPicker.PickAsync;
        var builder = BrowserAppBuilder.Create()
            // On-demand CJK fallback font for the Chinese UI labels (bundled under wwwroot/fonts).
            .UseFallbackFont("fonts/NotoSansSC-Regular.otf");
#if DEBUG
        builder.UseDevToolsPanel();
#endif
        return builder.RunApplicationAsync(new PicasaApplication(), args);
    }
}
