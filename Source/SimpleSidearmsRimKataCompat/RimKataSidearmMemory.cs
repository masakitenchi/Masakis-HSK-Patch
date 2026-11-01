using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using PeteTimesSix.SimpleSidearms;
using SimpleSidearms.rimworld;
using Verse;

namespace Core_SK_Patch.SimpleSidearmsRimKata;

[StaticConstructorOnStartup]
internal static class Bootstrap
{
    static Bootstrap()
    {
        // Run after both mods' startup constructors, including older embedded patches.
        LongEventHandler.ExecuteWhenFinished(Initialize);
    }

    private static void Initialize()
    {
        if (ModLister.GetActiveModWithIdentifier("PeteTimesSix.SimpleSidearms", ignorePostfix: true) == null ||
            ModLister.GetActiveModWithIdentifier("krwf.rimkata", ignorePostfix: true) == null)
            return;

        try
        {
            if (!RimKataSidearmMemory.Install(new Harmony(RimKataSidearmMemory.HarmonyId)))
                Log.Warning("[Core SK Patch] RimKata/Simple Sidearms compatibility skipped: secondary equip API not found or incompatible.");
        }
        catch (Exception exception)
        {
            Log.Error("[Core SK Patch] Could not install RimKata/Simple Sidearms compatibility: " + exception);
        }
    }
}

internal static class RimKataSidearmMemory
{
    internal const string HarmonyId = "regex.SKP.SimpleSidearmsRimKata";

    internal static bool Install(Harmony harmony)
    {
        // Reflection avoids a hard RimKata dependency and leaves absent-mod loads inert.
        Type type = AccessTools.TypeByName("KRWF.RimKata.RimKataWeaponSlotUtility");
        if (type == null)
            return false;
        MethodInfo equip = AccessTools.DeclaredMethod(type, "TryEquipSecondary",
            new[] { typeof(Pawn), typeof(ThingWithComps), typeof(bool) });
        if (equip == null || !equip.IsStatic || equip.ReturnType != typeof(bool))
            return false;

        MethodInfo postfix = AccessTools.DeclaredMethod(typeof(RimKataSidearmMemory), nameof(EquipSecondaryPostfix));
        var existing = Harmony.GetPatchInfo(equip)?.Postfixes;
        if (existing != null && existing.Any(patch => patch.PatchMethod == postfix ||
                patch.PatchMethod.DeclaringType?.FullName == "PeteTimesSix.SimpleSidearms.Compat.RimKata"))
            return true;

        harmony.Patch(equip, postfix: new HarmonyMethod(postfix));
        return true;
    }

    private static void EquipSecondaryPostfix(Pawn __0, ThingWithComps __1, bool __result)
    {
        // RimKata adds directly to the equipment container, bypassing AddEquipment.
        if (__result && __0.IsValidSidearmsCarrier())
            CompSidearmMemory.GetMemoryCompForPawn(__0)?.InformOfAddedSidearm(__1);
    }
}
