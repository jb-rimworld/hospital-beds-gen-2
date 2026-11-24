using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // Multiplies the realized natural healing of an injury while the pawn rests in one of our beds.
    // Covers vanilla wounds, scars-in-progress, and every More Injuries "InjuryBase" hediff for free.
    [HarmonyPatch]
    public static class Patch_Hediff_Injury_Heal
    {
        static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Hediff_Injury), "Heal", new[] { typeof(float) });
        }

        // __instance is typed as the base Hediff: AccessTools may resolve Heal to the base method,
        // so a non-injury hediff could reach here; we guard explicitly instead of relying on the cast.
        static void Prefix(Hediff __instance, ref float amount)
        {
            if (amount <= 0f) return;
            if (!(__instance is Hediff_Injury)) return;
            Pawn pawn = __instance.pawn;
            if (pawn == null) return;
            Building_Bed bed = HBG2Core.Gen2BedOf(pawn);
            if (bed == null) return;
            amount *= HBG2Core.WoundFactor(bed);
        }
    }
}
