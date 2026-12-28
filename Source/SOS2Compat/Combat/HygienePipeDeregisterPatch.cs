using System.Reflection;
using System.Reflection.Emit;

namespace Core_SK_Patch;

// Optional DBH integration: removing a pipe must not lazily rebuild its network.
[HarmonyPatch]
internal static class HygienePipeDeregisterPatch
{
    private static bool Prepare() => AccessTools.TypeByName("DubsBadHygiene.HygienePipeMapComp") != null;

    private static MethodBase TargetMethod() =>
        AccessTools.Method("DubsBadHygiene.HygienePipeMapComp:DeregisterPipe");

    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> list = instructions.ToList();

        Type pipeType = AccessTools.TypeByName("DubsBadHygiene.CompPipe");
        MethodInfo getter = AccessTools.PropertyGetter(pipeType, "pipeNet");
        FieldInfo cachedNet = AccessTools.Field(pipeType, "pipeNetRef");
        if (getter == null || cachedNet == null || cachedNet.FieldType != getter.ReturnType)
        {
            // 结构对不上就原样放行，不要让 Harmony 抛异常（抛了会连带整批补丁报错）。
            Log.Warning("SOS2Compat: DBH pipe cleanup patch skipped (incompatible pipe network members).");
            return list;
        }

        int reads = list.Count(instruction => instruction.Calls(getter));
        if (reads == 0)
        {
            // DBH 1.7 的 DeregisterPipe 已经直接读取 pipeNetRef，不再调用 pipeNet getter，无需替换。
            Log.Message("SOS2Compat: DBH pipe cleanup patch not needed (DeregisterPipe already uses pipeNetRef).");
            return list;
        }
        if (reads != 3)
        {
            Log.Warning($"SOS2Compat: DBH pipe cleanup patch skipped (expected 3 pipeNet reads, found {reads}).");
            return list;
        }

        foreach (CodeInstruction instruction in list)
        {
            if (instruction.Calls(getter))
            {
                // Preserve labels/exception blocks and the original null checks.
                // The rest of DeregisterPipe still removes cachedPipes, clears cells,
                // initializes an existing net and marks the grid dirty.
                instruction.opcode = OpCodes.Ldfld;
                instruction.operand = cachedNet;
            }
        }
        return list;
    }
}
