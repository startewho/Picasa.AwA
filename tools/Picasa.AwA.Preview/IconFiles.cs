using System;
using System.Collections.Generic;
using System.IO;
using AwAUI.Imaging;
using Picasa.AwA.App;

namespace Picasa.AwA.Preview;

internal static class IconFiles
{
    public static void Generate(string directory)
    {
        Directory.CreateDirectory(directory);
        int[] sizes = [1024, 512, 256, 128, 64, 48, 32, 24, 16];
        var pngs = new Dictionary<int, byte[]>();
        var temp = Path.Combine(directory, ".png-tmp");
        Directory.CreateDirectory(temp);
        try
        {
            foreach (int size in sizes)
            {
                using var bmp = AppIcon.CreateBitmap(size);
                string path = Path.Combine(temp, $"icon-{size}.png");
                PngCodec.Save(bmp, path);
                pngs[size] = File.ReadAllBytes(path);
            }
        }
        finally
        {
            try { Directory.Delete(temp, recursive: true); } catch { }
        }

        File.WriteAllBytes(Path.Combine(directory, "app-icon-1024.png"), pngs[1024]);
        File.WriteAllBytes(Path.Combine(directory, "app-icon-512.png"), pngs[512]);
        File.WriteAllBytes(Path.Combine(directory, "app-icon.png"), pngs[256]);
        File.WriteAllBytes(Path.Combine(directory, "app-icon-128.png"), pngs[128]);
        File.WriteAllBytes(Path.Combine(directory, "app-icon-64.png"), pngs[64]);
        File.WriteAllBytes(Path.Combine(directory, "app-icon-48.png"), pngs[48]);

        // Multi-resolution Windows icon with PNG-compressed entries (16..256).
        int[] icoSizes = [16, 24, 32, 48, 64, 128, 256];
        using var fs = File.Create(Path.Combine(directory, "app.ico"));
        using var bw = new BinaryWriter(fs);
        bw.Write((ushort)0);            // reserved
        bw.Write((ushort)1);            // type: icon
        bw.Write((ushort)icoSizes.Length);
        int offset = 6 + icoSizes.Length * 16;
        foreach (int size in icoSizes)
        {
            var data = pngs[size];
            bw.Write((byte)(size >= 256 ? 0 : size));
            bw.Write((byte)(size >= 256 ? 0 : size));
            bw.Write((byte)0);          // palette count
            bw.Write((byte)0);          // reserved
            bw.Write((ushort)1);        // planes
            bw.Write((ushort)32);       // bit count
            bw.Write((uint)data.Length);
            bw.Write((uint)offset);
            offset += data.Length;
        }
        foreach (int size in icoSizes) bw.Write(pngs[size]);
    }
}
