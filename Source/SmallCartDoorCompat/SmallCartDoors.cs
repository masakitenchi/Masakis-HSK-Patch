using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace Core_SK_Patch.SmallCartDoors;

[StaticConstructorOnStartup]
public static class Bootstrap
{
    static Bootstrap() => new Harmony("Core_SK_Patch.SmallCartDoors").PatchAll(typeof(Bootstrap).Assembly);
}

public static class CartDoorRules
{
    public static bool IsSmallCart(ThingDef def) => def != null
        && (def.defName == "MWB_WheelBarrow" || def.defName == "MWB_WheelBarrowLarge")
        && def.size.x == 1 && def.size.z <= 3;

    public static bool DoorIsPassable(Building_Door door) => door != null
        && door.Spawned && !door.Destroyed && door.FreePassage && door.HoldOpen
        && !door.IsForbidden(Faction.OfPlayer);
}

#pragma warning disable CS0618 // 1.7 里 CalculatePathCostFor 标了 Obsolete，但仍带 VehicleDef/Map，是唯一能拿到载具与地图的入口
[HarmonyPatch(typeof(VehiclePathGrid), nameof(VehiclePathGrid.CalculatePathCostFor))]
#pragma warning restore CS0618
public static class CartDoorPathCost
{
    [HarmonyPostfix]
    public static void Postfix(VehicleDef vehicleDef, Map map, IntVec3 cell, ref int __result)
    {
        if (__result < VehiclePathGrid.ImpassableCost || !CartDoorRules.IsSmallCart(vehicleDef)) return;
        var door = cell.GetEdifice(map) as Building_Door;
        if (!CartDoorRules.DoorIsPassable(door)) return;
        if (vehicleDef.properties.customThingCosts.TryGetValue(door.def, out int customCost)
            && customCost >= VehiclePathGrid.ImpassableCost) return;

        var terrain = map.terrainGrid.TerrainAt(cell);
        if (terrain == null || !VehiclePathGrid.PassableTerrainCost(vehicleDef, terrain, out int cost, null)) return;
        int thingsCost = 0;
        lock (map.thingGrid)
        {
            foreach (var thing in map.thingGrid.ThingsListAt(cell))
            {
                if (thing == null || !thing.Spawned || thing.Destroyed || thing is VehiclePawn) continue;
                // Only the already-open door gets an exception; overlapping obstacles still block.
                int itemCost = thing == door ? Math.Max(0, door.def.pathCost)
                    : VehiclePathGrid.ThingCostOf(vehicleDef, thing.def, null);
                if (itemCost >= VehiclePathGrid.ImpassableCost) return;
                thingsCost = Math.Max(thingsCost, itemCost);
            }
        }
        var weather = map.snowGrid.GetCategory(cell);
        if (!vehicleDef.properties.customWeatherCosts.TryGetValue(weather, out int weatherCost))
            weatherCost = WeatherBuildupUtility.MovementTicksAddOn(weather);
        __result = cost + thingsCost + Mathf.Clamp(weatherCost, 0, 450);
    }
}

// The framework normally shares region grids for equal-width vehicles with identical cost rules.
// The cart-specific door exception must not make a non-cart vehicle share that reachability grid.
[HarmonyPatch]
public static class SeparateCartRegions
{
    private static readonly FieldInfo VehicleField = AccessTools.Field(typeof(MapGridOwners.PathConfig), "vehicleDef");
    public static MethodBase TargetMethod() => typeof(MapGridOwners.PathConfig)
        .GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
        .Single(m => m.Name.EndsWith(".MatchesReachability", StringComparison.Ordinal));

    [HarmonyPrefix]
    public static bool Prefix(object __instance, object other, ref bool __result)
    {
        if (other is MapGridOwners.PathConfig
            && CartDoorRules.IsSmallCart((VehicleDef)VehicleField.GetValue(__instance))
                != CartDoorRules.IsSmallCart((VehicleDef)VehicleField.GetValue(other)))
        {
            __result = false;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(Building_Door), "ClearReachabilityCache", new[] { typeof(Map) })]
public static class RefreshCartDoors
{
    [HarmonyPostfix]
    public static void Postfix(Building_Door __instance, Map map)
    {
        if (map == null || !__instance.Spawned) return;
        var mapping = map.GetComponent<VehiclePathingSystem>();
        if (mapping == null) return;
        foreach (var def in DefDatabase<VehicleDef>.AllDefsListForReading)
        {
            if (!CartDoorRules.IsSmallCart(def)) continue;
            var data = mapping[def];
            if (data?.VehiclePathGrid == null || !data.VehiclePathGrid.Enabled) continue;
            data.VehiclePathGrid.RecalculatePerceivedPathCostUnderRect(__instance.OccupiedRect());
            data.VehicleReachability?.ClearCache();
        }
    }
}

[HarmonyPatch(typeof(CompForbiddable), nameof(CompForbiddable.Forbidden), MethodType.Setter)]
public static class RefreshForbiddenCartDoors
{
    [HarmonyPostfix]
    public static void Postfix(CompForbiddable __instance)
    {
        if (__instance.parent is Building_Door door && door.Spawned)
            RefreshCartDoors.Postfix(door, door.Map);
    }
}

// HoldOpen can change while FreePassage stays true, so the vanilla cache hook alone is insufficient.
[HarmonyPatch(typeof(Building_Door), "Tick")]
public static class RefreshHeldOpenCartDoors
{
    private sealed class DoorState
    {
        public bool Initialized;
        public bool HoldOpen;
    }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Building_Door, DoorState> states = new();

    [HarmonyPostfix]
    public static void Postfix(Building_Door __instance)
    {
        if (!__instance.Spawned) return;
        var state = states.GetValue(__instance, _ => new DoorState());
        if (state.Initialized && state.HoldOpen == __instance.HoldOpen) return;
        state.Initialized = true;
        state.HoldOpen = __instance.HoldOpen;
        RefreshCartDoors.Postfix(__instance, __instance.Map);
    }
}
