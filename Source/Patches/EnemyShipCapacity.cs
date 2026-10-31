using SK;
using SK.Events;

namespace Core_SK_Patch;

[HarmonyPatch(typeof(IncidentWorker_EnemyShipPart), "TryExecuteWorker")]
public static class EnemyShipCapacity
{
    [HarmonyPrefix]
    public static bool Prefix(IncidentWorker_RaidEnemy __instance, IncidentParms parms, ref bool __result)
    {
        __result = false;
        if (parms.target is not Map map)
            return false;

        var tracker = Find.World.GetComponent<WorldComponent_EnemyShipTracker>();
        int seed = Rand.Int;
        if (!__instance.CandidateFactions(parms)
            .Where(f => f.def.techLevel >= TechLevel.Industrial
                && SK_Utility.HasPawnGroupMakers(f, PawnGroupKindDefOf.Combat)
                && tracker.shipsByFaction.TryGetValue(f, out int count) && count > 0)
            .TryRandomElement(out Faction faction))
            return false;

        parms.faction = faction;
        int available = tracker.shipsByFaction[faction];
        __instance.ResolveRaidPoints(parms);
        parms.forced = true;
        parms.points = Math.Max(1500f, parms.points);
        parms.pawnGroupMakerSeed = seed;
        parms.raidArrivalMode = PawnsArrivalModeDefOf.CenterDrop;
        __instance.ResolveRaidStrategy(parms, PawnGroupKindDefOf.Combat);

        // Find a site before generating pawns so a failed event leaves no crew behind.
        if (!TryFindLandingCell(map, out IntVec3 firstCell))
            return false;

        var groupParms = IncidentParmsUtility.GetDefaultPawnGroupMakerParms(
            PawnGroupKindDefOf.Combat, parms, false);
        List<Pawn> pawns = PawnGroupMakerUtility.GeneratePawns(groupParms, false).ToList();
        if (pawns.Count == 0)
        {
            Log.Error("Got no pawns spawning enemy ships from parms " + parms);
            return false;
        }

        int requestedShips = Math.Min(available, DivideRoundUp(pawns.Count, 12));
        var landingCells = new List<IntVec3> { firstCell };
        for (int i = 1; i < requestedShips; i++)
        {
            if (!TryFindLandingCell(map, out IntVec3 cell))
                break;
            landingCells.Add(cell);
        }

        // Preserve the entire crew even if fewer landing sites can be found.
        int capacity = CalculateCapacity(12, pawns.Count, landingCells.Count);
        var targets = new List<TargetInfo>();
        int offset = 0;
        foreach (IntVec3 cell in landingCells)
        {
            if (offset >= pawns.Count)
                break;

            int count = Math.Min(capacity, pawns.Count - offset);
            var ship = (EnemyShipIncoming)ThingMaker.MakeThing(ThingDefOfLocal.EnemyShipIncoming);
            ship.parms = parms;
            ship.teamlist = pawns.GetRange(offset, count);
            GenSpawn.Spawn(ship, cell, map);
            offset += count;
            targets.Add(new TargetInfo(cell, map, false));
        }

        __instance.SendStandardLetter(__instance.GetLetterLabel(parms),
            __instance.GetLetterText(parms, pawns), __instance.GetLetterDef(), parms, targets);
        Find.StoryWatcher.statsRecord.numRaidsEnemy++;
        __result = true;
        return false;
    }

    private static bool TryFindLandingCell(Map map, out IntVec3 cell)
        => CellFinderLoose.TryFindSkyfallerCell(ThingDefOfLocal.EnemyShipIncoming, map,
            TerrainAffordanceDefOf.Walkable, out cell, 14, default, -1,
            false, true, true, true, true, false, null);

    internal static int CalculateCapacity(int normalCapacity, int pawnCount, int available)
        => Math.Max(normalCapacity, DivideRoundUp(pawnCount, available));

    internal static int DivideRoundUp(int count, int capacity)
        => count / capacity + (count % capacity == 0 ? 0 : 1);
}
