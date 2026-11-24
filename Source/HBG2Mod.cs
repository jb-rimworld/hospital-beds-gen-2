using UnityEngine;
using Verse;

namespace HospitalBedsGen2
{
    public class HBG2Mod : Mod
    {
        public static HBG2Settings Settings;

        public HBG2Mod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<HBG2Settings>();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Settings.DoWindowContents(inRect);
        }

        public override string SettingsCategory()
        {
            return "HBG2.Settings.Category".Translate();
        }

        // Re-apply cost/skill/stat mutations whenever the settings window is closed.
        public override void WriteSettings()
        {
            base.WriteSettings();
            DefMutator.ApplyAll();
        }
    }

    public class HBG2Settings : ModSettings
    {
        // Tier index: 0 = Herbal(1), 1 = Robotic(2), 2 = Cybernetic(3), 3 = Cheat bed(99).
        public const int TierCount = 4;

        // --- Per-tier healing magnitudes (player-tunable) ---
        // wound/infection are the SOLE wound-heal multipliers (the Heal prefix); bed_healPerDay stays at the
        // vanilla hospital baseline of 10 so the realized multiplier equals these numbers (no double-count).
        public float[] wound      = { 3f, 9f, 15f, 100f };   // wound/injury heal multiplier (code)
        public float[] infection  = { 2f, 5f, 10f, 100f };   // wound-infection heal multiplier (code)
        public float[] immunity   = { 2f, 3f, 5f, 50f };     // ImmunityGainSpeedFactor stat (def)
        public float[] surgery    = { 1.15f, 1.30f, 1.50f, 10f }; // SurgerySuccessChanceFactor stat (def)
        public float[] tend       = { 0.15f, 0.30f, 0.50f, 5f };  // MedicalTendQualityOffset stat (def)

        // --- General ---
        // Hide the base-game HospitalBed from the build menu (the Gen 2 beds replace it). On by default.
        public bool disableVanillaHospitalBed = true;

        // Tint the (otherwise grey) Gen 2 mattress textures by role — medical=blue, normal=green,
        // slave=yellow, prisoner=orange (same scheme as vanilla bed sheets). On by default.
        public bool colourBedsByRole = true;

        // --- Permanent-injury healing (top-level feature, NOT a cheat) ---
        // Cure old scars / permanent damage / chronic diseases while a pawn rests in a Gen 2 bed.
        public bool healPermanent = false;
        // Defer plain scar/chronic curing to Luciferium / Luci Heals More / Luciferium Overhaul when the pawn
        // is already being healed by one of those, so the same wound is never healed twice. On by default.
        public bool cooperateWithExternalLuci = true;
        // LEGACY (before 1.x upgrade): single/double beds started as personal beds when true. Replaced by
        // newBedsStartMedical. Still read and written so old settings files stay valid; no longer used.
        public bool bedsOwnableByDefault = true;

        // Newly built single and double Gen 2 beds start as medical (ward) beds, like hospital beds do.
        // Off = they start as personal beds an owner can sleep and heal in. Existing beds never change.
        public bool newBedsStartMedical = true;

        // Build menu: four dropdown groups (Single, Double, Royal, Animal) instead of 12 flat buttons.
        public bool buildMenuGroups = true;

        // Inspect pane block and info-card rows that show what the bed does right now.
        public bool inspectReadout = true;

        // One letter, once per game, when the first Gen 2 bed is built (explains personal vs. medical).
        public bool firstBedLetter = true;

        // Off (default): Gen 2 beds speed up injury-style recovery only. Anaesthesia and lactation never
        // speed up; drug overdose, food poisoning, starvation, drug highs/tolerance/addiction only when this is on.
        public bool speedUpDrugAndPoisonRecovery = false;

        // --- Cheat menu ---
        public bool enableCheats   = false;
        public bool costNormalBed  = false; // reduce build cost to the matching vanilla bed
        public bool costOneResource = false; // reduce build cost to a single resource (wins over costNormalBed)
        public bool skillToOne     = false; // construction skill prerequisite -> 1
        public bool luciHealPermanent = false; // LEGACY alias of healPermanent (kept for save-compat / migration)
        public bool enableCheatBed = false; // unlock the ultimate cheat bed

        // True when permanent-injury healing should run on a normal (non-cheat) Gen 2 bed.
        public bool HealPermanentActive => healPermanent || luciHealPermanent;

        private Vector2 scrollPos;

        // Defaults so "reset" works.
        private static readonly float[] dWound      = { 3f, 9f, 15f, 100f };
        private static readonly float[] dInfection  = { 2f, 5f, 10f, 100f };
        private static readonly float[] dImmunity   = { 2f, 3f, 5f, 50f };
        private static readonly float[] dSurgery    = { 1.15f, 1.30f, 1.50f, 10f };
        private static readonly float[] dTend       = { 0.15f, 0.30f, 0.50f, 5f };

        public static int IndexForTier(int tier)
        {
            if (tier >= 99) return 3;
            return Mathf.Clamp(tier - 1, 0, 2);
        }

        public void ResetDefaults()
        {
            dWound.CopyTo(wound, 0);
            dInfection.CopyTo(infection, 0);
            dImmunity.CopyTo(immunity, 0);
            dSurgery.CopyTo(surgery, 0);
            dTend.CopyTo(tend, 0);
        }

        public void DoWindowContents(Rect inRect)
        {
            var top = new Listing_Standard { maxOneColumn = true };
            top.Begin(inRect);
            top.Label("HBG2.Settings.Intro".Translate());
            top.Gap(4f);
            top.CheckboxLabeled("HBG2.Settings.DisableVanilla".Translate(), ref disableVanillaHospitalBed,
                "HBG2.Settings.DisableVanilla.Tip".Translate());
            top.Gap(4f);
            top.CheckboxLabeled("HBG2.Settings.ColourByRole".Translate(), ref colourBedsByRole,
                "HBG2.Settings.ColourByRole.Tip".Translate());
            top.Gap(4f);
            top.CheckboxLabeled("HBG2.Settings.BuildMenuGroups".Translate(), ref buildMenuGroups,
                "HBG2.Settings.BuildMenuGroups.Tip".Translate());
            top.CheckboxLabeled("HBG2.Settings.InspectReadout".Translate(), ref inspectReadout,
                "HBG2.Settings.InspectReadout.Tip".Translate());
            top.CheckboxLabeled("HBG2.Settings.FirstBedLetter".Translate(), ref firstBedLetter,
                "HBG2.Settings.FirstBedLetter.Tip".Translate());

            top.Gap(8f);
            top.CheckboxLabeled("HBG2.Settings.HealPermanent".Translate(), ref healPermanent,
                "HBG2.Settings.HealPermanent.Tip".Translate());
            if (healPermanent)
            {
                top.CheckboxLabeled("HBG2.Settings.CooperateLuci".Translate(), ref cooperateWithExternalLuci,
                    "HBG2.Settings.CooperateLuci.Tip".Translate());
            }
            top.Gap(4f);
            top.CheckboxLabeled("HBG2.Settings.NewBedsMedical".Translate(), ref newBedsStartMedical,
                "HBG2.Settings.NewBedsMedical.Tip".Translate());
            top.CheckboxLabeled("HBG2.Settings.WidenedRecovery".Translate(), ref speedUpDrugAndPoisonRecovery,
                "HBG2.Settings.WidenedRecovery.Tip".Translate());

            top.Gap(8f);
            top.CheckboxLabeled("HBG2.Settings.EnableCheats".Translate(), ref enableCheats,
                "HBG2.Settings.EnableCheats.Tip".Translate());

            if (enableCheats)
            {
                top.Gap(2f);
                top.CheckboxLabeled("   " + "HBG2.Settings.CostNormalBed".Translate(), ref costNormalBed,
                    "HBG2.Settings.CostNormalBed.Tip".Translate());
                top.CheckboxLabeled("   " + "HBG2.Settings.CostOneResource".Translate(), ref costOneResource,
                    "HBG2.Settings.CostOneResource.Tip".Translate());
                top.CheckboxLabeled("   " + "HBG2.Settings.SkillToOne".Translate(), ref skillToOne,
                    "HBG2.Settings.SkillToOne.Tip".Translate());
                top.CheckboxLabeled("   " + "HBG2.Settings.EnableCheatBed".Translate(), ref enableCheatBed,
                    "HBG2.Settings.EnableCheatBed.Tip".Translate());
            }

            top.GapLine();
            if (top.ButtonText("HBG2.Settings.ResetSliders".Translate()))
            {
                ResetDefaults();
            }
            float usedTop = top.CurHeight;
            top.End();

            int shownTiers = enableCheatBed ? 4 : 3;
            // Measure the real per-tier height so the scroll view always reaches the last tier.
            // DrawTier emits: 1 header label + 5x(label + slider) + 1 gapline.
            Text.Font = GameFont.Small;
            float lineH = Text.LineHeight;       // height of one Listing_Standard.Label row
            const float sliderH = 22f;           // Listing_Standard.Slider rect height
            const float spacing = 2f;            // Listing_Standard.verticalSpacing after each element
            const float gapLineH = 12f;          // Listing_Standard.GapLine default
            float perTier = (lineH + spacing)                                  // header
                          + 5f * (lineH + spacing + sliderH + spacing)         // 5 labelled sliders
                          + gapLineH;
            float viewH = shownTiers * perTier + 12f;

            Rect outRect = new Rect(inRect.x, inRect.y + usedTop + 8f, inRect.width, inRect.height - usedTop - 8f);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 20f, viewH);
            Widgets.BeginScrollView(outRect, ref scrollPos, viewRect);

            var l = new Listing_Standard { maxOneColumn = true };
            l.Begin(viewRect);
            DrawTier(l, 0, "HBG2.Settings.Tier1".Translate());
            DrawTier(l, 1, "HBG2.Settings.Tier2".Translate());
            DrawTier(l, 2, "HBG2.Settings.Tier3".Translate());
            if (enableCheatBed)
            {
                DrawTier(l, 3, "HBG2.Settings.TierCheat".Translate());
            }
            l.End();

            Widgets.EndScrollView();
        }

        private void DrawTier(Listing_Standard l, int i, string header)
        {
            bool cheat = i == 3;
            Text.Font = GameFont.Small;
            l.Label("<b>" + header + "</b>");
            wound[i]      = LabeledSlider(l, "HBG2.Settings.Wound".Translate(), wound[i], 1f, cheat ? 500f : 30f, "x{0:0.0}");
            infection[i]  = LabeledSlider(l, "HBG2.Settings.Infection".Translate(), infection[i], 1f, cheat ? 500f : 30f, "x{0:0.0}");
            immunity[i]   = LabeledSlider(l, "HBG2.Settings.Immunity".Translate(), immunity[i], 0.5f, cheat ? 100f : 15f, "x{0:0.00}");
            surgery[i]    = LabeledSlider(l, "HBG2.Settings.Surgery".Translate(), surgery[i], 1f, cheat ? 20f : 5f, "x{0:0.00}");
            tend[i]       = LabeledSlider(l, "HBG2.Settings.Tend".Translate(), tend[i], 0f, cheat ? 10f : 3f, "+{0:0.00}");
            l.GapLine();
        }

        private static float LabeledSlider(Listing_Standard l, string label, float val, float min, float max, string fmt)
        {
            l.Label(label + ":  " + string.Format(fmt, val));
            return l.Slider(val, min, max);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            for (int i = 0; i < TierCount; i++)
            {
                Scribe_Values.Look(ref wound[i], "wound" + i, dWound[i], true);
                Scribe_Values.Look(ref infection[i], "infection" + i, dInfection[i], true);
                Scribe_Values.Look(ref immunity[i], "immunity" + i, dImmunity[i], true);
                Scribe_Values.Look(ref surgery[i], "surgery" + i, dSurgery[i], true);
                Scribe_Values.Look(ref tend[i], "tend" + i, dTend[i], true);
            }
            Scribe_Values.Look(ref disableVanillaHospitalBed, "disableVanillaHospitalBed", true, true);
            Scribe_Values.Look(ref colourBedsByRole, "colourBedsByRole", true, true);
            Scribe_Values.Look(ref healPermanent, "healPermanent", false, true);
            Scribe_Values.Look(ref cooperateWithExternalLuci, "cooperateWithExternalLuci", true, true);
            Scribe_Values.Look(ref bedsOwnableByDefault, "bedsOwnableByDefault", true, true);
            Scribe_Values.Look(ref newBedsStartMedical, "newBedsStartMedical", true, true);
            Scribe_Values.Look(ref buildMenuGroups, "buildMenuGroups", true, true);
            Scribe_Values.Look(ref inspectReadout, "inspectReadout", true, true);
            Scribe_Values.Look(ref firstBedLetter, "firstBedLetter", true, true);
            Scribe_Values.Look(ref speedUpDrugAndPoisonRecovery, "speedUpDrugAndPoisonRecovery", false, true);
            Scribe_Values.Look(ref enableCheats, "enableCheats", false, true);
            Scribe_Values.Look(ref costNormalBed, "costNormalBed", false, true);
            Scribe_Values.Look(ref costOneResource, "costOneResource", false, true);
            Scribe_Values.Look(ref skillToOne, "skillToOne", false, true);
            Scribe_Values.Look(ref luciHealPermanent, "luciHealPermanent", false, true);
            Scribe_Values.Look(ref enableCheatBed, "enableCheatBed", false, true);

            // Migrate old users who had the buried cheat-drawer "Luciferium Edition" toggle on: keep it working
            // by promoting it to the new top-level setting.
            if (Scribe.mode == LoadSaveMode.PostLoadInit && luciHealPermanent)
                healPermanent = true;
        }
    }
}
