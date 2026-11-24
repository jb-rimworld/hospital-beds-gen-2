using System.Collections.Generic;
using HarmonyLib;
using JBFramework;
using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // Applies the settings to the bed defs through the framework's reversible def edits (KitDefEdits: one shared ledger, so another
    // mod's edit of the same field is never undone). Groups: "healing" (stats), "beds" (new-bed mode), "cheats" (costs, skill),
    // "groups" (build-menu dropdowns), "research" (the note on the vanilla project). Visibility of beds is NOT a def edit any more:
    // PlaceWorker_HBG2Gate hides them, so no architect category is rebuilt except when the grouping itself changes.
    public static class DefMutator
    {
        private static StatDef immunityStat, surgeryStat, tendStat;
        private static bool? groupsApplied;          // what the architect currently shows (null = startup state from XML)
        private static string researchNoteApplied;   // description we last set, to avoid churning the ledger

        private static void ResolveStats()
        {
            if (immunityStat == null) immunityStat = DefDatabase<StatDef>.GetNamedSilentFail("ImmunityGainSpeedFactor");
            if (surgeryStat == null) surgeryStat = DefDatabase<StatDef>.GetNamedSilentFail("SurgerySuccessChanceFactor");
            if (tendStat == null) tendStat = DefDatabase<StatDef>.GetNamedSilentFail("MedicalTendQualityOffset");
        }

        // Stat value a Gen 2 bed has while its tier does not heal (healing off): that of the vanilla hospital bed (or the stat default).
        private static float VanillaStat(StatDef stat)
        {
            var hb = DefDatabase<ThingDef>.GetNamedSilentFail("HospitalBed");
            if (hb?.statBases != null)
                foreach (var s in hb.statBases) if (s.stat == stat) return s.value;
            return stat.defaultBaseValue;
        }

        public static void ApplyAll()
        {
            var k = HBG2Features.K;
            if (k == null || k.Blocked) return;
            k.Run(KitMod.Core, "DefMutator.ApplyAll", () =>
            {
                ResolveStats();
                var ed = KitDefEdits.For(k);
                ApplyStats(ed);
                ApplyNewBedMode(ed);
                ApplyCheats(ed);
                ApplyResearchNote(ed);
                ApplyBuildMenuGroups(ed, HBG2Features.IsOn(HBG2Area.BuildMenuGroups));
            });
        }

        private static void ApplyStats(KitDefEdits ed)
        {
            foreach (var def in HBG2Core.BedDefs)
            {
                int idx = HBG2Core.IndexOf(def);
                bool active = HBG2Features.TierActive(idx);
                if (immunityStat != null) ed.SetStat(def, immunityStat, active ? HBG2Features.Immunity(idx) : VanillaStat(immunityStat), "healing");
                if (surgeryStat != null) ed.SetStat(def, surgeryStat, active ? HBG2Features.Surgery(idx) : VanillaStat(surgeryStat), "healing");
                if (tendStat != null) ed.SetStat(def, tendStat, active ? HBG2Features.Tend(idx) : VanillaStat(tendStat), "healing");
            }
        }

        // New single/double beds start medical (default) or personal. Royal, animal and miracle beds keep their XML default.
        // Vanilla applies bed_defaultMedical once when a bed first spawns, so existing beds never change.
        private static void ApplyNewBedMode(KitDefEdits ed)
        {
            bool medical = HBG2Features.IsOn(HBG2Area.NewBedsMedical);
            foreach (var def in HBG2Core.BedDefs)
            {
                var ext = def.GetModExtension<HBG2BedExtension>();
                if (def.building == null || ext == null || ext.isCheatBed) continue;
                if (ext.form != HBG2Form.Single && ext.form != HBG2Form.Double) continue;
                if (def.building.bed_defaultMedical != medical) ed.Set(def, "building.bed_defaultMedical", medical, "beds");
            }
        }

        private static void ApplyCheats(KitDefEdits ed)
        {
            bool on = HBG2Features.CheatsOn;
            bool skill = on && HBG2Features.Bool(HBG2Settings.SkillToOne);
            bool one = on && HBG2Features.Bool(HBG2Settings.CostOneResource);
            bool normal = on && !one && HBG2Features.Bool(HBG2Settings.CostNormalBed);
            ed.Restore("cheats");
            if (!skill && !one && !normal) return;
            foreach (var def in HBG2Core.BedDefs)
            {
                var ext = def.GetModExtension<HBG2BedExtension>();
                if (ext == null) continue;
                if (skill) ed.SetConstructionSkill(def, 1, "cheats");
                if (one)
                {
                    ed.Set(def, "costList", null, "cheats");
                    if (def.costStuffCount > 0) ed.Set(def, "costStuffCount", 1, "cheats");
                }
                else if (normal && !ext.isCheatBed)
                {
                    var vanilla = DefDatabase<ThingDef>.GetNamedSilentFail(VanillaBedFor(ext.form));
                    if (vanilla == null) continue;
                    ed.Set(def, "costStuffCount", vanilla.costStuffCount, "cheats");
                    ed.Set(def, "costList", Clone(vanilla.costList), "cheats");
                }
            }
        }

        private static string VanillaBedFor(HBG2Form form)
        {
            switch (form)
            {
                case HBG2Form.Double: return "DoubleBed";
                case HBG2Form.Royal: return "RoyalBed";
                case HBG2Form.Animal: return "AnimalBed";
                default: return "Bed";
            }
        }

        private static List<ThingDefCountClass> Clone(List<ThingDefCountClass> src)
        {
            if (src == null) return null;
            var o = new List<ThingDefCountClass>(src.Count);
            foreach (var c in src) o.Add(new ThingDefCountClass(c.thingDef, c.count));
            return o;
        }

        // The vanilla research project "Hospital bed" is NOT dead: it is a prerequisite of "Vitals monitor", which our beds link to.
        // It stays; while the vanilla bed is hidden its description says why.
        private static void ApplyResearchNote(KitDefEdits ed)
        {
            var proj = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("HospitalBed");
            if (proj == null) return;
            bool hidden = !HBG2Features.MayBuild(DefDatabase<ThingDef>.GetNamedSilentFail("HospitalBed"));
            if (!hidden)
            {
                if (researchNoteApplied != null) { ed.Restore("research"); researchNoteApplied = null; }
                return;
            }
            if (researchNoteApplied != null && proj.description == researchNoteApplied) return;
            if (researchNoteApplied != null) ed.Restore("research");
            string text = (proj.description ?? "") + "\n\n" + "HBG2.ResearchNote".Translate();
            ed.Set(proj, "description", text, "research");
            researchNoteApplied = text;
        }

        // Build-menu dropdown groups on/off. Off puts the beds back as flat buttons (designatorDropdown = null). Only this change
        // rebuilds an architect category (the ones holding our beds), because rebuilding forgets the material picked on its buttons.
        private static void ApplyBuildMenuGroups(KitDefEdits ed, bool on)
        {
            if (groupsApplied == on) return;
            bool startup = groupsApplied == null;
            groupsApplied = on;
            if (startup && on) return;                 // XML already has the groups
            var touched = new HashSet<DesignationCategoryDef>();
            if (on) ed.Restore("groups");
            else foreach (var def in HBG2Core.BedDefs) if (def.designatorDropdown != null) ed.Set(def, "designatorDropdown", null, "groups");
            foreach (var def in HBG2Core.BedDefs) if (def.designationCategory != null) touched.Add(def.designationCategory);
            RefreshArchitect(touched);
        }

        // Rebuild the given categories and the cached architect tab so a change shows up mid-game.
        private static void RefreshArchitect(IEnumerable<DesignationCategoryDef> categories)
        {
            try
            {
                foreach (var cat in categories) cat?.ResolveReferences();
                var arch = MainButtonDefOf.Architect?.TabWindow as MainTabWindow_Architect;
                if (arch != null) AccessTools.Method(typeof(MainTabWindow_Architect), "CacheDesPanels")?.Invoke(arch, null);
            }
            catch (System.Exception e)
            {
                HBG2Features.K?.Log.Warn("Beds", "Could not refresh the build menu: " + e.Message);
            }
        }
    }
}
