using System;
using System.Collections.Generic;
using AwAUI.Localization;
using AwAUI.UI;
using Picasa.AwA.Core;

namespace Picasa.AwA.App;

internal sealed class ViewerBody : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        bool slideshow = store.IsSlideshowActive.Value;
        bool showStrip = store.FilmstripOpen.Value && !slideshow;
        return new Fragment(
        [
            new ViewerTopBar(),
            new Div
            {
                Class = "viewer-body",
                Children =
                [
                    new Div
                    {
                        Class = "viewer-main",
                        Children =
                        [
                            new ViewerStage(),
                            new InfoPanel(),
                        ],
                    },
                    showStrip ? new Filmstrip() : null,
                    new ViewerStatusBar(),
                    new SlideshowOverlay(),
                ],
            },
        ]);
    }
}

internal sealed class ViewerStatusBar : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        if (store.IsSlideshowActive.Value) return new Fragment();
        var entries = store.Entries.Value;
        int index = store.ActiveIndex.Value;
        var header = store.ActiveHeader.Value;
        var phase = store.Phase.Value;
        var note = store.FrameNote.Value;
        bool playing = store.IsAnimationPlaying.Value;

        var children = new NodeList();
        if (index >= 0 && index < entries.Count)
        {
            var item = entries[index].Item;
            children.Add(new Text(item.Name) { Class = "status-file" });
            string formatId = header?.FormatId ?? FormatCatalog.IdFromExtension(item.Extension);
            children.Add(new Text(formatId == "unknown" ? this.T("format.unknown") : FormatCatalog.NameOf(formatId)) { Class = "status-meta" });
            if (item.SizeBytes > 0) children.Add(new Text(DisplayFormatting.FileSize(item.SizeBytes, store.Language.Value)) { Class = "status-meta hide-mobile" });
        }
        if (header is not null)
        {
            children.Add(new Text($"{header.Width}×{header.Height}") { Class = "status-meta hide-mobile" });
            if (header.IsHdr) children.Add(new Text("HDR") { Class = "status-accent" });
            if (header.FrameKind == FrameKind.Animation && header.FrameCount > 1)
                children.Add(new Text(playing ? this.T("viewer.status.animationPlaying") : this.T("viewer.status.animationPaused")) { Class = "status-meta" });
        }
        children.Add(new Div { Class = "status-spacer" });
        if (phase == DocumentPhase.Loading)
        {
            children.Add(new Text(this.T("viewer.status.decoding")) { Class = "status-accent" });
        }
        else if (!string.IsNullOrEmpty(note))
        {
            children.Add(new Text(note) { Class = "status-accent" });
        }
        else
        {
            children.Add(new Text(this.T("viewer.status.hint")) { Class = "status-meta desktop-only" });
        }

        return new Div { Class = "viewer-status", Children = children };
    }
}
