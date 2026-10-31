using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Core_SK_Patch;

[StaticConstructorOnStartup]
public static class SomeThingsFloatFishTrapBootstrap
{
    static SomeThingsFloatFishTrapBootstrap()
    {
        if (!ModsConfig.IsActive("mlie.somethingsfloat"))
            return;

        MethodBase target = SomeThingsFloatFishTrapCompat.FindTarget();
        if (target == null)
        {
            Log.Warning("[Core SK Patch] Some Things Float fish-trap compatibility skipped: movement method not found.");
            return;
        }

        new Harmony("com.reggex.HSKPatch.SomeThingsFloatFishTrap")
            .CreateClassProcessor(typeof(SomeThingsFloatFishTrapCompat)).Patch();
    }
}

[HarmonyPatch]
public static class SomeThingsFloatFishTrapCompat
{
    internal static MethodBase FindTarget()
    {
        Type type = AccessTools.TypeByName("SomeThingsFloat.FloatingThings_MapComponent");
        return type == null ? null : AccessTools.Method(type, "tryToFindNewPosition",
            new[] { typeof(Thing), typeof(IntVec3).MakeByRefType() });
    }

    private static MethodBase TargetMethod() => FindTarget();

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        MethodInfo lookup = AccessTools.Method(typeof(GridsUtility), nameof(GridsUtility.GetFirstBuilding),
            new[] { typeof(IntVec3), typeof(Map) });
        var calls = code.Select((instruction, index) => new { instruction, index })
            .Where(entry => entry.instruction.Calls(lookup)).Select(entry => entry.index).ToList();

        // The first lookup decides whether the current cell retains an item.
        // The other two lookups protect candidate destination cells; leave them intact.
        if (calls.Count != 3)
        {
            Log.Warning($"[Core SK Patch] Some Things Float fish-trap compatibility skipped: expected 3 building lookups, found {calls.Count}.");
            return code;
        }

        int index = calls[0];
        // Keep labels/exception markers on the first instruction of the replacement.
        code[index].opcode = OpCodes.Ldarg_1;
        code[index].operand = null;
        code.Insert(index + 1, new CodeInstruction(OpCodes.Call,
            AccessTools.Method(typeof(SomeThingsFloatFishTrapCompat), nameof(GetRetentionBuilding))));
        return code;
    }

    private static Building GetRetentionBuilding(IntVec3 cell, Map map, Thing floatingThing)
    {
        return RetentionBuilding(cell.GetFirstBuilding(map), floatingThing);
    }

    internal static Building RetentionBuilding(Building building, Thing floatingThing)
    {
        if (floatingThing == null || building?.def?.defName != "HSK_FishTrap" ||
            !(building is Building_Storage storage))
            return building;

        StorageSettings settings = storage.GetStoreSettings();
        // A rejected item is merely passing through this ground cell, not caught by the net.
        // Allowed fish, ordinary storage and STF's own nets retain their original behavior.
        return settings != null && !settings.AllowedToAccept(floatingThing) ? null : building;
    }
}
