using System.Linq;
using HarmonyLib;
using JBFramework;
using RimWorld;
using UnityEngine;
using Verse;

namespace HospitalBedsGen2
{
    // Switchable feature areas. HBG2Features.IsOn is the ONE place that says whether an area is active; every feature asks it.
    public enum HBG2Area
    {
        BuildMenuGroups,   // four build-menu dropdown groups (Single, Double, Royal, Animal)
        InspectReadout,    // inspect-pane block + info-card rows
        FirstBedLetter,    // one-time letter when the first Gen 2 bed of a game is built
        RoleColour,        // mattress tint by role
        NewBedsMedical,    // new single/double beds start as medical (ward) beds
        PermanentCure,     // slow cure of scars / permanent injuries in Gen 2 beds
        WidenedRecovery    // also speed up drug / poisoning recovery (off = deny list active)
    }

    public static class HBG2Features
    {
        // Null only before RimWorld created the mod class (never in game code).
        public static KitMod K => Framework.Of<HBG2Mod>();

        public static bool On(string section) => K?.On(section) == true;
        public static bool Bool(string key) { var k = K; return k != null && k.GetBool(key); }
        public static float Get(string key, float fallback) { var k = K; return k != null ? k.Get(key) : fallback; }

        // G13a: a switched-off section starts nothing new; what is already built keeps working unless this global switch says so.
        public static bool OffStopsWorking => Bool(HBG2Settings.OffStopsWorking);
        static bool BuiltKeepsWorking(string section) => On(section) || !OffStopsWorking;

        public static bool IsOn(HBG2Area area)
        {
            switch (area)
            {
                case HBG2Area.BuildMenuGroups: return Bool(HBG2Settings.BuildMenuGroups) && MaterialMenuPatched;
                case HBG2Area.InspectReadout: return Bool(HBG2Settings.InspectReadout) && BuiltKeepsWorking(HBG2Settings.Beds);
                case HBG2Area.FirstBedLetter: return Bool(HBG2Settings.FirstBedLetter) && On(HBG2Settings.Beds);
                case HBG2Area.RoleColour: return Bool(HBG2Settings.ColourByRole) && BuiltKeepsWorking(HBG2Settings.Beds);
                case HBG2Area.NewBedsMedical: return Bool(HBG2Settings.NewBedsMedical);
                case HBG2Area.PermanentCure: return On(HBG2Settings.Healing) && Bool(HBG2Settings.HealPermanent);
                case HBG2Area.WidenedRecovery: return On(HBG2Settings.Healing) && Bool(HBG2Settings.WidenedRecovery);
                default: return true;
            }
        }

        // Healing as a whole (section "healing"): off = every Gen 2 bed heals like a vanilla hospital bed.
        public static bool HealingOn => On(HBG2Settings.Healing);

        // A built miracle bed keeps its powers while the Cheats section is off (hidden), unless switched-off sections stop working.
        public static bool MiracleWorks => BuiltKeepsWorking(HBG2Settings.Cheats);

        // Cheat effects on building (costs, skill) only while the Cheats section is on (shown and switched on).
        public static bool CheatsOn => On(HBG2Settings.Cheats);

        // May a new one of this def be placed right now (PlaceWorker_HBG2Gate)? Built and minified things are never blocked.
        public static bool MayBuild(BuildableDef def)
        {
            var td = def as ThingDef;
            if (td == null) return true;
            if (td.defName == "HospitalBed") return !(On(HBG2Settings.Beds) && Bool(HBG2Settings.HideVanillaBed));
            if (!HBG2Core.IsGen2Bed(td)) return true;
            if (!On(HBG2Settings.Beds)) return false;
            if (td.GetModExtension<HBG2BedExtension>()?.isCheatBed == true) return CheatsOn && Bool(HBG2Settings.CheatBed);
            return true;
        }

        // Value of a per-tier setting, live.
        public static float Wound(int idx) => Get(HBG2Settings.WoundKey(idx), HBG2Settings.DWound[idx]);
        public static float Infection(int idx) => Get(HBG2Settings.InfectionKey(idx), HBG2Settings.DInfection[idx]);
        public static float Immunity(int idx) => Get(HBG2Settings.ImmunityKey(idx), HBG2Settings.DImmunity[idx]);
        public static float Surgery(int idx) => Get(HBG2Settings.SurgeryKey(idx), HBG2Settings.DSurgery[idx]);
        public static float Tend(int idx) => Get(HBG2Settings.TendKey(idx), HBG2Settings.DTend[idx]);

        // Does a bed of this tier heal with its Gen 2 values right now (healing on; a miracle bed also needs MiracleWorks)?
        public static bool TierActive(int idx) => HealingOn && (idx != 3 || MiracleWorks);

        // FW-REQUEST: KitMaterialMenu has no "is the shared patch applied?" query. The groups must stay off when it is missing
        // (a bed picked from a dropdown would otherwise skip the material menu), so we look for the framework's postfix ourselves.
        static int patchCheckFrame = -1000; static bool patchCached = true;
        public static bool MaterialMenuPatched
        {
            get
            {
                if (Time.frameCount - patchCheckFrame < 600 && patchCheckFrame >= 0) return patchCached;
                patchCheckFrame = Time.frameCount;
                try
                {
                    var target = AccessTools.Method(typeof(Designator_Dropdown), "GetDesignatorSelectAction", new[] { typeof(Event), typeof(Designator) });
                    var info = target == null ? null : Harmony.GetPatchInfo(target);
                    patchCached = info != null && info.Postfixes.Any(p => p.PatchMethod?.DeclaringType?.Name == "Patch_KitDropdownMaterialMenu");
                }
                catch { patchCached = false; }
                return patchCached;
            }
        }
    }
}
