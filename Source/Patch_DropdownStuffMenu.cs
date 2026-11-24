using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // Gen 2 beds are made from stuff (metal / wood / stone). Vanilla's Designator_Dropdown selects the chosen
    // Designator_Build WITHOUT calling Designator_Build.ProcessInput, which is the only place that opens the
    // material menu. Without this patch a bed picked from a dropdown would silently use the fallback material
    // (default stuff, or the first stockpiled one) and could wait forever for a material the colony lacks.
    //
    // Fix: wrap the select action of the dropdown. For our beds only, after the normal selection we call
    // Designator_Build.ProcessInput, which opens the usual "Herbal recovery bed (steel) ..." material menu.
    // Verified against the 1.7 decompile: Designator_Dropdown.GetDesignatorSelectAction(Event, Designator)
    // returns the Action run when a flyout entry is clicked.
    [HarmonyPatch]
    public static class Patch_DropdownStuffMenu
    {
        static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Designator_Dropdown), "GetDesignatorSelectAction");
        }

        static void Postfix(Event ev, Designator des, ref Action __result)
        {
            if (__result == null) return;
            var build = des as Designator_Build;
            var def = build?.PlacingDef as ThingDef;
            if (def == null || !def.MadeFromStuff || !HBG2Core.IsGen2Bed(def)) return;

            Action original = __result;
            __result = () =>
            {
                original();
                build.ProcessInput(ev);
            };
        }
    }
}
