using RimWorld;
using HarmonyLib;
using LudeonTK;
using System.Reflection;
using Verse;


namespace Core_SK_Patch;

[StaticConstructorOnStartup]
public class StopDebugMsg
{
    static StopDebugMsg()
    {
        if (AccessTools.Method("WoodenCart.CartDebug:Log") is MethodInfo method)
        {
            new Harmony("regex.WoodenCartDbgMsg").Patch(method, new HarmonyMethod(NoDebug));
            Log.Message("[Core_SK_Patch]:: Wood Cart Debug Message Removed!");
        }
        else
        {
            Log.Error("[Core_SK_Patch]:: Wood Cart Debug Log Method Not Found!");
        }
    }

    public static bool NoDebug()
    {
        return false;
    }
}
