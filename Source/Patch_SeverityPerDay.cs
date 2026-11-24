using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // Accelerates self-healing conditions driven by HediffComp_SeverityPerDay (e.g. More Injuries'
    // Concussion, FractureHealing, HearingLossTemporary). Deny list: see HBG2Core.MayAccelerateRecovery. We multiply ONLY the negative
    // (healing) part of this comp's own contribution, so worsening conditions are never sped up.
    //
    // 1.6 note: HediffComp_SeverityPerDay no longer overrides CompPostTick — the base virtual
    // HediffComp.CompPostTick is empty, so the old AccessTools.Method(typeof(HediffComp_SeverityPerDay),
    // "CompPostTick") patch resolved to that empty body and was a silent no-op (the Postfix always saw
    // delta == 0). The per-tick severity logic now lives in
    // HediffComp_SeverityModifierBase.CompPostTickInterval(ref float severityAdjustment, int delta),
    // reached via Pawn.DoTick -> Pawn.TickInterval -> Pawn_HealthTracker.HealthTickInterval ->
    // Hediff.PostTickInterval -> HediffWithComps.PostTickInterval, which accumulates each comp's
    // contribution into a shared severityAdjustment and then applies it to Severity.
    //
    // SeverityPerDay does NOT override the method; it inherits it from the base, so AccessTools resolves
    // the base MethodInfo and we patch that. The base is shared by sibling comps (Immunizable,
    // TendDuration, GrowthMode) that also route through it, so we gate on the runtime comp type to keep
    // the effect scoped to SeverityPerDay exactly as the original patch intended.
    [HarmonyPatch]
    public static class Patch_HediffComp_SeverityPerDay
    {
        static MethodBase TargetMethod()
        {
            // Inherited by HediffComp_SeverityPerDay; declared on the base in 1.6.
            return AccessTools.Method(typeof(HediffComp_SeverityModifierBase), "CompPostTickInterval");
        }

        static void Prefix(ref float severityAdjustment, int delta, out float __state)
        {
            __state = severityAdjustment;
        }

        static void Postfix(HediffComp __instance, ref float severityAdjustment, int delta, float __state)
        {
            if (!(__instance is HediffComp_SeverityPerDay)) return;
            // This comp's own contribution this tick (severityAdjustment accumulates across comps).
            float contribution = severityAdjustment - __state;
            if (contribution >= 0f) return; // only accelerate healing, never worsening
            // Cheapest test first (most pawns are not in a Gen 2 bed), the framework's settings read only for pawns that are.
            Pawn pawn = __instance.parent != null ? __instance.parent.pawn : null;
            if (pawn == null) return;
            Building_Bed bed = HBG2Core.Gen2BedOf(pawn);
            if (bed == null) return;
            if (!HBG2Features.HealingOn) return;
            // Deny list: anaesthesia, lactation, drug highs, and (unless the setting is on) overdose / poisoning /
            // starvation / addiction / tolerance recovery are not injuries and must not be sped up.
            if (!HBG2Core.MayAccelerateRecovery(__instance.parent.def)) return;
            severityAdjustment = __state + contribution * HBG2Core.WoundFactor(bed);
        }
    }
}
