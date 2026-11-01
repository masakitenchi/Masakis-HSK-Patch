using RimWorld.Planet;

namespace Core_SK_Patch;

[HarmonyPatch]
public class WorldComponent_EnemyShipTracker : WorldComponent
{
    #region Harmony
    [HarmonyPatch(typeof(SK.Events.Building_EnemyShipPart), nameof(SK.Events.Building_EnemyShipPart.SpawnSetup))]
    [HarmonyPostfix]
    public static void RegisterShip(SK.Events.Building_EnemyShipPart __instance)
    {
        Find.World.GetComponent<WorldComponent_EnemyShipTracker>().Register(__instance);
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

    public void Register(SK.Events.Building_EnemyShipPart ship)
    {
        ship.shipDestroyedByForce -= ShipDestoyedByForce;
        ship.shipDestroyedByForce += ShipDestoyedByForce;
    }

}
