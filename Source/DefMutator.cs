using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // Applies the player-configured stat values to the bed defs, and the cost/skill cheats,
    // keeping a snapshot of originals so the cheats can be toggled back off.
    public static class DefMutator
    {
        private static bool captured;
        private static readonly Dictionary<string, List<ThingDefCountClass>> origCostList = new Dictionary<string, List<ThingDefCountClass>>();
        private static readonly Dictionary<string, int> origStuffCount = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> origSkill = new Dictionary<string, int>();
        private static readonly Dictionary<string, bool> origMedical = new Dictionary<string, bool>();
        private static readonly Dictionary<string, DesignatorDropdownGroupDef> origDropdown = new Dictionary<string, DesignatorDropdownGroupDef>();
        private static string origHospitalBedResearchDesc;

        // Each bed's auto-generated Blueprint/Frame ThingDefs. RimWorld copies constructionSkillPrerequisite
        // into these at load, and the construction-skill check reads the FRAME's copy — so changing only the
        // building def at runtime never lowers the requirement. We must update these in lockstep.
        private static readonly Dictionary<string, List<ThingDef>> buildAuxByBed = new Dictionary<string, List<ThingDef>>();

        private static StatDef immunityStat;
        private static StatDef surgeryStat;
        private static StatDef tendStat;

        // Snapshot of the vanilla HospitalBed's build-menu category so the "disable it" toggle is reversible.
        private static DesignationCategoryDef origHospitalBedCat;
        private static bool hospitalBedCaptured;

        private static void ResolveStats()
        {
            if (immunityStat == null) immunityStat = DefDatabase<StatDef>.GetNamedSilentFail("ImmunityGainSpeedFactor");
            if (surgeryStat == null) surgeryStat = DefDatabase<StatDef>.GetNamedSilentFail("SurgerySuccessChanceFactor");
            if (tendStat == null) tendStat = DefDatabase<StatDef>.GetNamedSilentFail("MedicalTendQualityOffset");
        }

        private static List<ThingDefCountClass> Clone(List<ThingDefCountClass> src)
        {
            if (src == null) return null;
            var o = new List<ThingDefCountClass>(src.Count);
            foreach (var c in src) o.Add(new ThingDefCountClass(c.thingDef, c.count));
            return o;
        }

        private static void CaptureOriginals()
        {
            if (captured) return;
            foreach (var d in HBG2Core.BedDefs)
            {
                origCostList[d.defName] = Clone(d.costList);
                origStuffCount[d.defName] = d.costStuffCount;
                origSkill[d.defName] = d.constructionSkillPrerequisite;
                if (d.building != null) origMedical[d.defName] = d.building.bed_defaultMedical;
                origDropdown[d.defName] = d.designatorDropdown;
            }

            // Map each bed to its generated Blueprint/Frame defs (those whose entityDefToBuild is the bed),
            // so the construction-skill cheat can update them too (see buildAuxByBed comment).
            var bedSet = new HashSet<ThingDef>(HBG2Core.BedDefs);
            foreach (var td in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (td.entityDefToBuild is ThingDef bed && bedSet.Contains(bed))
                {
                    if (!buildAuxByBed.TryGetValue(bed.defName, out var list))
                    {
                        list = new List<ThingDef>();
                        buildAuxByBed[bed.defName] = list;
                    }
                    list.Add(td);
                }
            }

            captured = true;
        }

        public static void ApplyAll()
        {
            var s = HBG2Mod.Settings;
            if (s == null) return;
            ResolveStats();
            CaptureOriginals();

            foreach (var def in HBG2Core.BedDefs)
            {
                var ext = def.GetModExtension<HBG2BedExtension>();
                if (ext == null) continue;
                int idx = HBG2Settings.IndexForTier(ext.tier);

                // --- Healing stats driven from the per-tier sliders ---
                // (bed_healPerDay stays at the XML baseline of 10 — the Heal prefix is the sole wound multiplier.)
                if (immunityStat != null) def.SetStatBaseValue(immunityStat, s.immunity[idx]);
                if (surgeryStat != null) def.SetStatBaseValue(surgeryStat, s.surgery[idx]);
                if (tendStat != null) def.SetStatBaseValue(tendStat, s.tend[idx]);

                // --- Ownable (non-medical) tier beds so scarred colonists can be assigned to heal overnight ---
                // Only the single/double human tier beds are toggled; Royal beds are already ownable, and the
                // cheat/animal beds keep their XML default. bed_canBeMedical stays true so the player can still
                // flip any individual bed to Medical for a ward.
                if (def.building != null && origMedical.TryGetValue(def.defName, out bool origMed))
                {
                    bool tierSingleOrDouble = ext.form == HBG2Form.Single || ext.form == HBG2Form.Double;
                    // New single/double beds start medical (default) or personal; existing beds are not touched,
                    // vanilla applies bed_defaultMedical once when a bed is first spawned.
                    def.building.bed_defaultMedical =
                        tierSingleOrDouble ? HBG2Features.IsOn(HBG2Area.NewBedsMedical) : origMed;
                }

                // --- Restore costs/skill to original, then re-apply cheats on top ---
                def.costList = Clone(origCostList[def.defName]);
                def.costStuffCount = origStuffCount[def.defName];
                def.constructionSkillPrerequisite = origSkill[def.defName];

                bool cheatsOn = s.enableCheats;
                if (cheatsOn && s.skillToOne)
                {
                    def.constructionSkillPrerequisite = 1;
                }

                // Propagate the final skill requirement to the bed's Blueprint/Frame defs — that's what the
                // construction-skill check actually reads (the building def's value alone does nothing here).
                if (buildAuxByBed.TryGetValue(def.defName, out var auxDefs))
                {
                    for (int i = 0; i < auxDefs.Count; i++)
                    {
                        auxDefs[i].constructionSkillPrerequisite = def.constructionSkillPrerequisite;
                    }
                }

                if (cheatsOn && s.costOneResource)
                {
                    def.costList = null;
                    if (def.costStuffCount > 0) def.costStuffCount = 1;
                }
                else if (cheatsOn && s.costNormalBed && !ext.isCheatBed)
                {
                    // The cheat bed always stays at its 1-resource cost.
                    ApplyVanillaBedCost(def, ext.form);
                }
            }

            ToggleCheatBed(s.enableCheats && s.enableCheatBed);
            ApplyVanillaHospitalBed(s.disableVanillaHospitalBed);
            ApplyHospitalBedResearchNote(s.disableVanillaHospitalBed);
            ApplyBuildMenuGroups(HBG2Features.IsOn(HBG2Area.BuildMenuGroups));
        }

        // Build-menu dropdown groups on/off. Off puts the beds back as flat buttons (designatorDropdown = null).
        // Only touches the architect when something actually changes, because rebuilding a category
        // forgets the material the player picked on its buttons.
        private static void ApplyBuildMenuGroups(bool on)
        {
            var touched = new HashSet<DesignationCategoryDef>();
            foreach (var def in HBG2Core.BedDefs)
            {
                if (!origDropdown.TryGetValue(def.defName, out var orig)) continue;
                DesignatorDropdownGroupDef target = on ? orig : null;
                if (def.designatorDropdown == target) continue;
                def.designatorDropdown = target;
                if (def.designationCategory != null) touched.Add(def.designationCategory);
            }
            if (touched.Count > 0) RefreshArchitect(touched);
        }

        // Rebuild the given categories and the cached architect tab so a change shows up mid-game.
        private static void RefreshArchitect(IEnumerable<DesignationCategoryDef> categories)
        {
            try
            {
                foreach (var cat in categories) cat?.ResolveReferences();
                var arch = MainButtonDefOf.Architect.TabWindow as MainTabWindow_Architect;
                if (arch != null)
                {
                    AccessTools.Method(typeof(MainTabWindow_Architect), "CacheDesPanels")?.Invoke(arch, null);
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[HospitalBedsGen2] Could not refresh the build menu: " + e.Message);
            }
        }

        // The vanilla research project "Hospital bed" is NOT dead: it is a prerequisite of "Vitals monitor",
        // which our beds link to. It stays visible; while the vanilla bed is hidden its description says so.
        private static void ApplyHospitalBedResearchNote(bool vanillaHidden)
        {
            var proj = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("HospitalBed");
            if (proj == null) return;
            if (origHospitalBedResearchDesc == null) origHospitalBedResearchDesc = proj.description ?? "";
            proj.description = vanillaHidden
                ? origHospitalBedResearchDesc + "\n\n" + "HBG2.ResearchNote".Translate()
                : origHospitalBedResearchDesc;
        }

        // Remove (or restore) the base-game HospitalBed from the build menu. The Gen 2 beds replace it; this is
        // on by default. Snapshots the original designationCategory so toggling the setting back off restores it.
        private static void ApplyVanillaHospitalBed(bool disable)
        {
            var hb = DefDatabase<ThingDef>.GetNamedSilentFail("HospitalBed");
            if (hb == null) return;

            if (!hospitalBedCaptured) { origHospitalBedCat = hb.designationCategory; hospitalBedCaptured = true; }

            DesignationCategoryDef target = disable ? null : origHospitalBedCat;
            if (hb.designationCategory == target) return;

            DesignationCategoryDef old = hb.designationCategory;
            hb.designationCategory = target;
            try
            {
                old?.ResolveReferences();
                target?.ResolveReferences();

                var arch = MainButtonDefOf.Architect.TabWindow as MainTabWindow_Architect;
                if (arch != null)
                {
                    AccessTools.Method(typeof(MainTabWindow_Architect), "CacheDesPanels")?.Invoke(arch, null);
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[HospitalBedsGen2] Could not toggle the vanilla hospital bed: " + e.Message);
            }
        }

        // The cheat beds (single + royal double) are only buildable when enabled; add/remove them from the menu.
        private static readonly string[] CheatBedDefNames = { "HBG2_CheatBed", "HBG2_CheatBedDouble" };

        private static void ToggleCheatBed(bool on)
        {
            DesignationCategoryDef target = on ? DefDatabase<DesignationCategoryDef>.GetNamedSilentFail("Furniture") : null;
            bool changed = false;
            var touched = new HashSet<DesignationCategoryDef>();

            foreach (var name in CheatBedDefNames)
            {
                var cheat = DefDatabase<ThingDef>.GetNamedSilentFail(name);
                if (cheat == null || cheat.designationCategory == target) continue;
                if (cheat.designationCategory != null) touched.Add(cheat.designationCategory);
                cheat.designationCategory = target;
                if (target != null) touched.Add(target);
                changed = true;
            }
            if (!changed) return;

            RefreshArchitect(touched);
        }

        private static void ApplyVanillaBedCost(ThingDef def, HBG2Form form)
        {
            string vanillaName;
            switch (form)
            {
                case HBG2Form.Double: vanillaName = "DoubleBed"; break;
                case HBG2Form.Royal: vanillaName = "RoyalBed"; break;
                case HBG2Form.Animal: vanillaName = "AnimalBed"; break;
                default: vanillaName = "Bed"; break; // Single + Cheat fall back to the basic bed
            }

            var vanilla = DefDatabase<ThingDef>.GetNamedSilentFail(vanillaName);
            if (vanilla == null) return;

            def.costStuffCount = vanilla.costStuffCount;
            def.costList = Clone(vanilla.costList);
        }
    }
}
