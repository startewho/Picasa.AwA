using System;
using Sdcb.SimdCodecs;
#if PICASA_ENABLE_HEIF
using Sdcb.SimdCodecs.Heif;
#endif

namespace Picasa.AwA.Imaging;

public static class CodecBootstrapper
{
    private static int s_initialized;
    private static int s_heifRegistered;

    public static bool HeifAvailable => s_heifRegistered == 1;

    /// <summary>Registers optional codecs once. Safe to call from every host head.</summary>
    public static void RegisterBuiltins(bool enableHeif = true)
    {
        if (enableHeif) RegisterHeif();
        if (System.Threading.Interlocked.Exchange(ref s_initialized, 1) == 1) return;
    }

    private static void RegisterHeif()
    {
#if PICASA_ENABLE_HEIF
        if (System.Threading.Interlocked.Exchange(ref s_heifRegistered, 1) == 1) return;
        try
        {
            ImageCodecs.Register(HeifImageDecoder.Registration);
        }
        catch
        {
            System.Threading.Interlocked.Exchange(ref s_heifRegistered, 0);
            throw;
        }
#endif
    }
}
