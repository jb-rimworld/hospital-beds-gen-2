using System;
using System.Collections.Generic;
using System.Linq;
using JBFramework;
using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // Central cache + helpers. Everything reads settings live so slider changes take effect at once.
    [StaticConstructorOnStartup]
    public static class HBG2Core
    {
        // Custom Building StatDef that carries a StatPart_Quality, so our code-driven factors scale with
        // bed quality (and Quality Factors auto-discovers it -> Legendary beds get even crazier).
        public static StatDef HealRateFactorStat;

        public static HediffDef WoundInfectionDef;

        // Genuine wound infections only (not general diseases, not ZombieLand's ZombieInfection).
        // Vanilla WoundInfection + its child ScariaInfection; others can be added by name here.
        private static readonly string[] WoundInfectionNames = { "WoundInfection", "ScariaInfection" };
        public static readonly HashSet<HediffDef> WoundInfectionDefs = new HashSet<HediffDef>();

        // All Gen2 bed defs, discovered once at startup via the mod extension.
        public static readonly List<ThingDef> BedDefs = new List<ThingDef>();

        // Extra non-chronic conditions the Luciferium-Edition cheat should also cure (matches LHM).
        public static readonly string[] ExtraCurableDefNames =
        {
            "ChemicalDamageSevere", "ChemicalDamageModerate", "Cirrhosis", "TraumaSavant"
        };

        // MIFB clinical-death / cardiac locks the cheat bed clears (resolved softly). Verified current:
        // the two MIFB_*CardiacArrest defs (Organ Failure mod) + CardiacArrest (More Injuries Continued)
        // have NOT been renamed; vanilla HeartAttack was the only gap and is added here.
        public static readonly string[] CheatRemoveDefNames =
        {
            "MIFB_MissingHeartCardiacArrest", "MIFB_TraumaticHeartCardiacArrest", "CardiacArrest", "HeartAttack"
        };

        // Vanilla + injury-mod conditions that a Luciferium-Edition bed should ALSO add to the strong-cure
        // set even though they aren't surgery-removable or brain-damage (HeartAttack is vanilla, chronic).
        private static readonly string[] ExtraSeriousDefNames = { "HeartAttack" };

        // The "serious lasting condition" set driven down strongly each scan (overpowering self-worsening):
        // every surgery-removable bad hediff (Fracture, HemorrhagicStroke, SpinalCordParalysis, LungCollapse,
        // vanilla HearingLoss, …), every More Injuries brain-damage symptom, and the curated extras.
        // Built once at startup; future-proof (auto-adapts to other injury mods' surgery-removable conditions).
        public static readonly HashSet<HediffDef> SeriousCurableDefs = new HashSet<HediffDef>();

        // Cardiac / clinical-death lock HediffDefs (resolved from CheatRemoveDefNames), cleared by the cheat bed.
        public static readonly List<HediffDef> CardiacLockDefs = new List<HediffDef>();

        // Vital organ parts the cheat bed restores so MIFB organ-failure / heart locks self-clear.
        public static readonly List<BodyPartDef> VitalPartDefs = new List<BodyPartDef>();

        // "Regrowing limb" hediff types from LHM and our Luciferium Overhaul — never strip them (they ARE the
        // limb growing back). Soft-resolved so both are optional.
        public static readonly Type RegrowingType = GenTypes.GetTypeInAnyAssembly("LHM.Hediff_RegrowingBodyPart");
        public static readonly Type RegrowingTypeLO = GenTypes.GetTypeInAnyAssembly("LuciferiumOverhaul.Hediff_LORegrowing");

        // Even More Injuries / Diagnostics interop (soft): never passively cure a disease the player hasn't
        // diagnosed yet (its HediffComp_Diagnosable.Known == false), nor one explicitly flagged EMI_NoPassiveCure
        // (realistic-lethal cancers/chronics that should stay a threat even on a cheat bed). All soft-resolved.
        public static readonly Type NoPassiveCureType = GenTypes.GetTypeInAnyAssembly("EvenMoreInjuries.Diagnosis.EMI_NoPassiveCure");
        public static readonly Type DiagnosableType = GenTypes.GetTypeInAnyAssembly("EvenMoreInjuries.Diagnostics.HediffComp_Diagnosable");
        private static readonly System.Reflection.PropertyInfo DiagnosableKnownProp =
            DiagnosableType != null ? DiagnosableType.GetProperty("Known") : null;

        // --- Which SeverityPerDay recoveries a Gen 2 bed may speed up (M2) ---
        // Class per HediffDef, filled once at startup so the per-tick postfix is a single read-only dictionary lookup.
        private const byte AlwaysAllowed = 0, HardDenied = 1, SoftDenied = 2;
        private static readonly Dictionary<HediffDef, byte> recoveryClass = new Dictionary<HediffDef, byte>();
        // Never sped up, whatever the setting: anaesthesia (RimWard's whole loop depends on its duration) and lactation.
        private static readonly string[] HardDenyNames = { "Anesthetic", "Lactating" };
        // Only sped up when the player asks for it (setting): overdose, food poisoning, starvation recovery.
        // Drug tolerance, addiction and every non-bad hediff (drug highs) are classified structurally below.
        private static readonly string[] SoftDenyNames = { "DrugOverdose", "FoodPoisoning", "BioStarvation" };

        private static byte ClassifyRecovery(HediffDef def)
        {
            for (int i = 0; i < HardDenyNames.Length; i++) if (def.defName == HardDenyNames[i]) return HardDenied;
            // overdose, poisoning, starvation, addiction, tolerance: only with the setting (tolerance is not "bad" in the defs,
            // so this test comes before the isBad rule, or the setting could never reach it)
            for (int i = 0; i < SoftDenyNames.Length; i++) if (def.defName == SoftDenyNames[i]) return SoftDenied;
            if (def.IsAddiction || def.HasComp(typeof(HediffComp_DrugEffectFactor))) return SoftDenied;
            if (!def.isBad) return HardDenied; // highs, buffs, anything that is not a condition: let it run its course
            return AlwaysAllowed;
        }

        // True if a Gen 2 bed may speed up this hediff's negative SeverityPerDay.
        public static bool MayAccelerateRecovery(HediffDef def)
        {
            if (def == null) return false;
            byte c;
            if (!recoveryClass.TryGetValue(def, out c)) c = ClassifyRecovery(def); // def added after startup: no caching, still safe
            if (c == AlwaysAllowed) return true;
            if (c == HardDenied) return false;
            return HBG2Features.IsOn(HBG2Area.WidenedRecovery);
        }

        static HBG2Core()
        {
            foreach (var hd in DefDatabase<HediffDef>.AllDefsListForReading)
            {
                recoveryClass[hd] = ClassifyRecovery(hd);
            }

            HealRateFactorStat = DefDatabase<StatDef>.GetNamedSilentFail("HBG2_HealRateFactor");
            WoundInfectionDef = DefDatabase<HediffDef>.GetNamedSilentFail("WoundInfection");

            foreach (var name in WoundInfectionNames)
            {
                var def = DefDatabase<HediffDef>.GetNamedSilentFail(name);
                if (def != null) WoundInfectionDefs.Add(def);
            }

            foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.HasModExtension<HBG2BedExtension>())
                {
                    BedDefs.Add(def);
                }
            }

            BuildSeriousCurableSet();

            foreach (var name in CheatRemoveDefNames)
            {
                var def = DefDatabase<HediffDef>.GetNamedSilentFail(name);
                if (def != null) CardiacLockDefs.Add(def);
            }

            foreach (var name in new[] { "Heart", "Lung", "Kidney", "Liver" })
            {
                var part = DefDatabase<BodyPartDef>.GetNamedSilentFail(name);
                if (part != null) VitalPartDefs.Add(part);
            }
        }

        // The "this is a surgery-only permanent condition" signal: any RecipeDef whose removesHediff targets a
        // bad, non-added-part hediff. Plus More Injuries' brain-damage symptoms (no removal recipe; identified
        // by their shared BrainDamageTreatmentProps_ModExtension), plus curated extras (vanilla HeartAttack).
        private static void BuildSeriousCurableSet()
        {
            foreach (var recipe in DefDatabase<RecipeDef>.AllDefsListForReading)
            {
                HediffDef rh = recipe.removesHediff;
                if (rh != null && rh.isBad && rh.addedPartProps == null && !IsElectiveCondition(rh))
                {
                    SeriousCurableDefs.Add(rh);
                }
            }

            Type brainDamageExt = GenTypes.GetTypeInAnyAssembly(
                "MoreInjuries.HealthConditions.BrainDamage.BrainDamageTreatmentProps_ModExtension");
            if (brainDamageExt != null)
            {
                foreach (var def in DefDatabase<HediffDef>.AllDefsListForReading)
                {
                    if (def.modExtensions != null && def.modExtensions.Any(e => brainDamageExt.IsInstanceOfType(e)))
                    {
                        SeriousCurableDefs.Add(def);
                    }
                }
            }

            foreach (var name in ExtraSeriousDefNames)
            {
                var def = DefDatabase<HediffDef>.GetNamedSilentFail(name);
                if (def != null) SeriousCurableDefs.Add(def);
            }

            // The shared classifier knows lasting conditions that have no surgery recipe either (a modded chronic condition of any shape).
            try
            {
                foreach (var def in KitHealth.DefsOfKind(KitHealKind.Chronic))
                    if (def != null && !def.chronic) SeriousCurableDefs.Add(def);
            }
            catch (Exception) { /* the classifier never throws; this is belt and braces at startup */ }
        }

        // Some surgery-removable hediffs are ELECTIVE medical states the player chose, not injuries — chiefly
        // contraception/sterilization (Vasectomy, ImplantedIUD, TubalLigation). They default isBad=true and are
        // reachable via removesHediff recipes (ReverseVasectomy, RemoveIUD), so they must be excluded or a bed
        // would silently un-sterilize colonists. Keyed off preventsPregnancy + the Sterilized tags (future-proof).
        private static bool IsElectiveCondition(HediffDef def)
        {
            if (def.preventsPregnancy) return true;
            if (def.tags != null && (def.tags.Contains("Sterilized") || def.tags.Contains("ReversibleSterilized")))
                return true;
            return false;
        }

        // LHM compatibility: a regrowing-limb hediff must never be picked/stripped by our permanent-heal logic.
        public static bool IsRegrowing(Hediff h)
        {
            if (h?.def == null) return false;
            if (RegrowingType != null && RegrowingType.IsInstanceOfType(h)) return true;
            if (RegrowingTypeLO != null && RegrowingTypeLO.IsInstanceOfType(h)) return true;
            return h.def.defName == "RegrowingBodypart" || h.def.defName == "LO_RegrowingBodypart";
        }

        // True if a hediff should be excluded from passive (Luciferium/cheat-bed) cure because Even More Injuries
        // marked it no-passive-cure, or because it is still undiagnosed (Diagnostics mod present, Known == false).
        public static bool IsPassiveCureBlocked(Hediff h)
        {
            if (h?.def == null) return false;
            // Only block passive cure when the Diagnostics mod is active (HediffComp_Diagnosable lives in it). Without
            // Diagnostics there is no hidden-diagnosis system, so the cheat/Luci bed cures everything as normal.
            if (DiagnosableType == null) return false;
            if (NoPassiveCureType != null && h.def.modExtensions != null
                && h.def.modExtensions.Any(e => NoPassiveCureType.IsInstanceOfType(e)))
                return true;
            if (DiagnosableType != null && DiagnosableKnownProp != null && h is HediffWithComps hwc && hwc.comps != null)
            {
                for (int i = 0; i < hwc.comps.Count; i++)
                {
                    if (DiagnosableType.IsInstanceOfType(hwc.comps[i]))
                    {
                        object known = DiagnosableKnownProp.GetValue(hwc.comps[i]);
                        if (known is bool b && !b) return true;
                        break;
                    }
                }
            }
            return false;
        }

        // Touching any member runs the static constructor; called from OnDefsLoaded so the order is explicit.
        public static void EnsureInit() { }

        // True when a map holds at least one Gen 2 bed (O(1) per def through ListerThings). Used as the
        // early-out of the periodic scan, so a colony without our beds pays almost nothing.
        public static bool MapHasGen2Bed(Map map)
        {
            if (map == null) return false;
            for (int i = 0; i < BedDefs.Count; i++)
            {
                if (map.listerThings.AnyThingWithDef(BedDefs[i])) return true;
            }
            return false;
        }

        public static bool IsGen2Bed(ThingDef def)
        {
            return def != null && def.HasModExtension<HBG2BedExtension>();
        }

        // The Gen2 bed the pawn is currently resting in (null if none).
        public static Building_Bed Gen2BedOf(Pawn pawn)
        {
            if (pawn == null) return null;
            Building_Bed bed = pawn.CurrentBed();
            if (bed != null && IsGen2Bed(bed.def)) return bed;
            return null;
        }

        // Quality multiplier from our custom stat (1.0 at Normal; >1 for high quality; QF can push further).
        public static float QualityMult(Building_Bed bed)
        {
            if (HealRateFactorStat == null || bed == null) return 1f;
            return bed.GetStatValue(HealRateFactorStat);
        }

        // Health check of the Quality Factors entry: QF works by rewriting the quality part of every stat that has one, so the
        // integration is intact while our stat still carries a quality part (QF's own or vanilla's). If QF (or anything) stripped it,
        // bed quality would silently stop scaling the healing factors, and the Compatibility page says so.
        public static bool QualityScalingIntact =>
            HealRateFactorStat?.parts != null && HealRateFactorStat.parts.Any(p => p != null && p.GetType().Name.Contains("Quality"));

        public static string TierLabel(ThingDef def)
        {
            return ("HBG2.Tier." + TierOf(def)).Translate().ToString();
        }

        public static int TierOf(ThingDef def)
        {
            var ext = def.GetModExtension<HBG2BedExtension>();
            return ext != null ? ext.tier : 1;
        }

        public static int IndexOf(ThingDef def) => HBG2Settings.IndexForTier(TierOf(def));

        // Effective, quality-scaled wound-heal multiplier for a bed (1 while healing is off).
        public static float WoundFactor(Building_Bed bed)
        {
            if (bed == null) return 1f;
            return WoundFactor(bed.def, QualityMult(bed));
        }

        // Effective, quality-scaled wound-infection multiplier for a bed (1 while healing is off).
        public static float InfectionFactor(Building_Bed bed)
        {
            if (bed == null) return 1f;
            return InfectionFactor(bed.def, QualityMult(bed));
        }

        // Same factors for a ThingDef plus an explicit quality multiplier (info card of an unbuilt bed).
        public static float WoundFactor(ThingDef def, float qualityMult)
        {
            if (def == null) return 1f;
            int idx = IndexOf(def);
            return HBG2Features.TierActive(idx) ? HBG2Features.Wound(idx) * qualityMult : 1f;
        }

        public static float InfectionFactor(ThingDef def, float qualityMult)
        {
            if (def == null) return 1f;
            int idx = IndexOf(def);
            return HBG2Features.TierActive(idx) ? HBG2Features.Infection(idx) * qualityMult : 1f;
        }

        public static bool IsCheatBed(Building_Bed bed)
        {
            var ext = bed.def.GetModExtension<HBG2BedExtension>();
            return ext != null && ext.isCheatBed;
        }

        // Genuine wound infections only (explicit set) — not general diseases or modded "infections".
        public static bool IsWoundInfection(Hediff h)
        {
            return h?.def != null && WoundInfectionDefs.Contains(h.def);
        }

        public static bool IsImmunizable(Hediff h)
        {
            return h?.def != null && h.def.HasComp(typeof(HediffComp_Immunizable));
        }

        // True if some OTHER system is already curing this pawn's permanent wounds, so we should not
        // double-heal the same scars. The signal is the vanilla comp HediffComp_HealPermanentWounds, which
        // vanilla Luciferium carries and which both Luci Heals More and (a subclass in) Luciferium Overhaul
        // inherit — so a single `is` check catches all of them, no reflection or hard reference needed.
        public static bool ExternalPermanentHealerActive(Pawn pawn)
        {
            var hs = pawn?.health?.hediffSet?.hediffs;
            if (hs == null) return false;
            for (int i = 0; i < hs.Count; i++)
            {
                if (hs[i] is HediffWithComps hwc && hwc.comps != null)
                {
                    for (int j = 0; j < hwc.comps.Count; j++)
                    {
                        if (hwc.comps[j] is HediffComp_HealPermanentWounds) return true;
                    }
                }
            }
            return false;
        }
    }
}
