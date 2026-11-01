using HarmonyLib;
using Verse;
using RimWorld;
using System.Collections.Generic;
using System.Xml;
using System.Reflection;

namespace Core_SK_Patch;

[StaticConstructorOnStartup]
[HarmonyPatch]
public static class RecipeAvailability
{
    [HarmonyPatch(typeof(RecipeDef), nameof(RecipeDef.AvailableOnNow))]
    [HarmonyPostfix]
    public static void CheckFacilities(RecipeDef __instance, Thing thing, ref bool __result)
    {
        if (__result)
            __result = HasRequiredFacility(__instance, thing);
    }

    public static bool HasRequiredFacility(RecipeDef recipe, Thing thing)
    {
        var link = thing?.def.GetModExtension<FacilityLink>();
        if (recipe == null || link?.unlockBy == null ||
            !link.unlockBy.TryGetValue(recipe, out var required))
            return true;

        var facilities = thing.TryGetComp<CompAffectedByFacilities>();
        return required != null && facilities != null &&
            facilities.LinkedFacilitiesListForReading.Exists(
                f => f != null && f.def == required);
    }

    [HarmonyPatch(typeof(Bill_Production), nameof(Bill_Production.ShouldDoNow))]
    [HarmonyPostfix]
    public static void CheckBillFacilities(Bill_Production __instance, ref bool __result)
    {
        if (__result)
            __result = HasRequiredFacility(__instance.recipe, __instance.billStack?.billGiver as Thing);
    }

    static RecipeAvailability()
    {
        new Harmony("regex.RecipeAvailability").PatchAll(Assembly.GetExecutingAssembly());
    }
}

public class FacilityLink : DefModExtension
{
    public Dictionary<RecipeDef, ThingDef> unlockBy = new();

    public void LoadDataFromXmlCustom(XmlNode xmlRoot)
    {
        XmlNode entries = xmlRoot["unlockBy"];
        if (entries == null)
            return;

        foreach (XmlNode node in entries.ChildNodes)
        {
            if (node is not XmlElement)
                continue;

            XmlDocument document = node.OwnerDocument;
            XmlElement entry = document.CreateElement("li");
            XmlElement key = document.CreateElement("key");
            XmlElement value = document.CreateElement("value");

            key.InnerText = node.Name;
            value.InnerText = node.InnerText.Trim();

            entry.AppendChild(key);
            entry.AppendChild(value);

            DirectXmlCrossRefLoader.RegisterDictionaryWantsCrossRef(
                unlockBy, entry, nameof(FacilityLink));
        }
    }
}
