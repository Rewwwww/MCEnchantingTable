using System.Reflection;
using BaseLib.Abstracts;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;

namespace MCEnchantingTable.MCEnchantingTableCode.Networking;

[HarmonyPatch]
internal static class BaseLibLobbyReceiverPatch
{
    private static Action<INetGameService>? _register;
    private static Action<INetGameService>? _unregister;

    private static bool Prepare()
    {
        // Some BaseLib builds target the host constructor twice. Check the
        // installed patches so corrected builds keep their own receivers.
        if (!HasMisplacedClientPatch()) return false;

        _register = Bind("Register");
        _unregister = Bind("Unregister");
        if (_register is not null && _unregister is not null) return true;
        MainFile.Logger.Error("[Lobby rules] BaseLib lobby receiver compatibility methods are unavailable.");
        return false;
    }

    private static IEnumerable<MethodBase> TargetMethods()
    {
        var client = AccessTools.GetDeclaredConstructors(typeof(NetClientGameService)).Single();
        var host = AccessTools.GetDeclaredConstructors(typeof(NetHostGameService)).Single();
        // A corrected build with the same version may already patch the client constructor.
        if (Harmony.GetPatchInfo(client)?.Postfixes.Any(p => p.owner == "BaseLib") != true)
            yield return client;

        // On the affected binary the misplaced client patch also registers a second host receiver.
        if (HasMisplacedClientPatch())
            yield return host;
    }

    private static bool HasMisplacedClientPatch()
    {
        var host = AccessTools.GetDeclaredConstructors(typeof(NetHostGameService)).Single();
        return Harmony.GetPatchInfo(host)?.Postfixes.Any(p => p.owner == "BaseLib" &&
            p.PatchMethod.DeclaringType?.Name == "NetClientCustomMessagePatches") == true;
    }

    private static Action<INetGameService>? Bind(string name) =>
        AccessTools.DeclaredMethod(typeof(CustomMessageWrapper), name, [typeof(INetGameService)])
            ?.CreateDelegate<Action<INetGameService>>();

    [HarmonyPostfix, HarmonyPriority(Priority.Last)]
    private static void NormalizeReceiver(INetGameService __instance)
    {
        // BaseLib removes only its own delegate. The receiver follows the lifetime of this service.
        _unregister!(__instance);
        _register!(__instance);
    }
}
