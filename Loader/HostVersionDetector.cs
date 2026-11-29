using MegaCrit.Sts2.Core.Debug;

namespace MCEnchantingTable.Loader;

internal enum HostApiFamily { Unknown, Beta, Release }

internal static class HostVersionDetector
{
    internal static HostApiFamily Detect(out string diagnostics)
    {
        var release = ReleaseInfoManager.Instance.ReleaseInfo;
        diagnostics = $"release_info version={release?.Version ?? "missing"}";
        return release?.Version switch
        {
            "v0.111.1" => HostApiFamily.Release,
            "v0.114.0" => HostApiFamily.Beta,
            _ => HostApiFamily.Unknown
        };
    }
}
