using RimWorld.Planet;

namespace Core_SK_Patch;

[HarmonyPatch]
public class WorldComponent_EnemyShipTracker : WorldComponent
{
    #region Harmony
    // Core_SK 1.7 removed Building_EnemyShipPart.shipDestroyedByForce; hook Destroy instead.
    [HarmonyPatch(typeof(SK.Events.Building_EnemyShipPart), nameof(SK.Events.Building_EnemyShipPart.Destroy))]
    [HarmonyPostfix]
    public static void OnShipPartDestroyed(SK.Events.Building_EnemyShipPart __instance, DestroyMode mode)
    {
        // Vanish: the ship leaves normally after unloading its crew (EnemyShipOutcome) - not a kill.
        if (mode == DestroyMode.Vanish || mode == DestroyMode.WillReplace)
            return;

        Find.World?.GetComponent<WorldComponent_EnemyShipTracker>()
            ?.ShipDestoyedByForce(__instance.Faction ?? __instance.parms?.faction);
    }

    [HarmonyPatch(typeof(IncidentWorker_PawnsArrive), "CandidateFactions", new[] { typeof(IncidentParms), typeof(bool) })]
    [HarmonyPostfix]
    public static void CheckShipCount(
    IncidentWorker_PawnsArrive __instance,
    ref IEnumerable<Faction> __result)
    {
        if (__instance is not SK.Events.IncidentWorker_EnemyShipPart)
            return;

        var tracker = Find.World
            .GetComponent<WorldComponent_EnemyShipTracker>();

        __result = __result.Where(f =>
            tracker.shipsByFaction.TryGetValue(f, out int count)
            && count > 0);
    }

    #endregion
    public Dictionary<Faction, int> shipsByFaction = new();
    public List<Faction> factions;
    public List<int> ints;

    public WorldComponent_EnemyShipTracker(World world) : base(world)
    {
    }

    private bool initialized;

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref initialized, "enemyShipsInitialized", false);
        Scribe_Collections.Look(
            ref shipsByFaction, "shipsByFaction",
            LookMode.Reference, LookMode.Value, ref factions, ref ints);
    }

    public override void FinalizeInit(bool fromLoad)
    {
        base.FinalizeInit(fromLoad);

        shipsByFaction ??= new Dictionary<Faction, int>();

        if (initialized)
            return;

        InitializeShipCounts();
        initialized = true;
    }

    private void InitializeShipCounts()
    {
        for (int i = 0; i < Find.World.factionManager.allFactions.Count; i++)
        {
            Faction fac = Find.World.factionManager.allFactions[i];
            if (fac.def.techLevel < TechLevel.Industrial) continue;
            shipsByFaction[fac] = Rand.RangeInclusive(3, 20);
        }
    }
    public void ShipDestoyedByForce(Faction faction)
    {
        if (faction == null ||
            !shipsByFaction.TryGetValue(faction, out int count))
            return;

        shipsByFaction[faction] = Math.Max(0, count - 1);

    }


}
