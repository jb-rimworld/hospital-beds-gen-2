using System;
using System.Collections.Generic;
using HarmonyLib;
using Verse;

namespace HospitalBedsGen2
{
    // HBG2_HealMapComponent keeps no saved state (its countdowns re-prime after a load), but RimWorld writes every map component
    // into the save by class name. A save written that way logs "Could not find class" once the mod is removed. So while a map is
    // saved, our component is taken out of the list and put back right after (also when saving throws). Loading is untouched:
    // saves of 1.x that still contain the node load into the existing class.
    [HarmonyPatch(typeof(Map), nameof(Map.ExposeData))]
    public static class Patch_MapSaveWithoutHealComponent
    {
        static void Prefix(Map __instance, out List<(int index, MapComponent comp)> __state)
        {
            __state = null;
            if (Scribe.mode != LoadSaveMode.Saving || __instance?.components == null) return;
            var comps = __instance.components;
            for (int i = comps.Count - 1; i >= 0; i--)
            {
                if (!(comps[i] is HBG2_HealMapComponent)) continue;
                (__state ?? (__state = new List<(int, MapComponent)>())).Add((i, comps[i]));
                comps.RemoveAt(i);
            }
        }

        static Exception Finalizer(Map __instance, List<(int index, MapComponent comp)> __state, Exception __exception)
        {
            if (__state == null || __instance?.components == null) return __exception;
            for (int i = __state.Count - 1; i >= 0; i--)
            {
                var (index, comp) = __state[i];
                if (__instance.components.Contains(comp)) continue;
                __instance.components.Insert(Math.Min(index, __instance.components.Count), comp);
            }
            return __exception;
        }
    }
}
