namespace Core_SK_Patch;

/// <summary>
/// Creates an autosave just before a raid incident is executed. Patching the
/// shared entry point keeps this working for enemy raids, friendly raids and
/// modded workers that derive from <see cref="IncidentWorker_Raid"/>.
/// </summary>
[HarmonyPatch]
public static class SaveBeforeFiringIncidents
{
    [HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute))]
    [HarmonyPrefix]
    public static void Prefix(IncidentWorker __instance)
    {
        if (!Settings.AutoSaveBeforeRaid || __instance is not IncidentWorker_Raid || Current.Game == null)
        {
            return;
        }

        // DoAutosave writes through the normal autosave path, including the
        // "Saving..." indicator and the rotating autosave file names.
        Find.Autosaver?.DoAutosave();
    }
}
