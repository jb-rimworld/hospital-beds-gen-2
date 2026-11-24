using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HospitalBedsGen2
{
    // COLOUR FIX. HBG2 bed textures are flat greyscale mattresses drawn with shaderType Cutout, which
    // multiplies the whole texture by Building_Bed.DrawColor. Because HBG2 beds are MadeFromStuff, vanilla
    // DrawColor returns the (grey-ish) stuff colour and the role-aware colour lives in DrawColorTwo — but
    // the Cutout shader never reads DrawColorTwo, so the bed always renders grey.
    //
    // Fix: for HBG2 beds, feed the DrawColorTwo *value* into the DrawColor getter the Cutout shader uses.
    // DrawColorTwo already encodes the exact vanilla colour matrix the user wants (medical=blue, normal=green,
    // slave=yellow lighter/darker, prisoner=orange lighter/darker) AND folds in RimWard/Hospital tier blues
    // via their own DrawColorTwo postfixes — so this one line reuses every existing colour rule.
    //
    // The result is lerped slightly toward white so the mattress quilting and metal-frame detail of the
    // single-channel texture stay legible instead of becoming a flat saturated block (vanilla keeps frame
    // detail because the frame uses the stuff colour while only the sheet uses DrawColorTwo).
    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.DrawColor), MethodType.Getter)]
    public static class Patch_BedDrawColor
    {
        // How far to blend the role tint toward white. Higher = paler/more detail, lower = more saturated.
        // Exposed as a const so it is trivial to tune.
        private const float WhitenAmount = 0.15f;

        private static void Postfix(Building_Bed __instance, ref Color __result)
        {
            // Respect the player toggle (default ON).
            if (HBG2Core.S != null && !HBG2Core.S.colourBedsByRole) return;

            ThingDef def = __instance.def;
            if (!HBG2Core.IsGen2Bed(def)) return;

            // Keep the golden Archotech "cheat" slab as authored — its look is intentional, not role-based.
            var ext = def.GetModExtension<HBG2BedExtension>();
            if (ext != null && ext.isCheatBed) return;

            // Honour beds that opt out of sheet colouring (matches the vanilla DrawColorTwo gate).
            if (def.building != null && !def.building.bed_UseSheetColor) return;

            // Reuse vanilla + RimWard + Hospital colour logic, then keep texture detail readable.
            __result = Color.Lerp(__instance.DrawColorTwo, Color.white, WhitenAmount);
        }
    }
}
