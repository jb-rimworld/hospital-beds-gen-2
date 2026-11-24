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
            return "Hospital Beds Gen 2";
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
        // Make the tier single/double beds ownable (non-medical) by default so an assigned scarred colonist
        // actually sleeps in one and heals overnight. On by default (you can still flip any bed to medical).
        public bool bedsOwnableByDefault = true;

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
            top.Label("Hospital Beds Gen 2 — tune every healing knob. Wound/infection sliders apply live; stat, cost and skill changes apply when you close this window.");
            top.Gap(4f);
            top.CheckboxLabeled("Disable the vanilla hospital bed", ref disableVanillaHospitalBed,
                "Removes the base-game hospital bed from the build menu, since the Gen 2 beds replace it. Vanilla hospital beds already placed stay; you just can't build new ones. Applies when you close this window.");
            top.Gap(4f);
            top.CheckboxLabeled("Colour beds by role", ref colourBedsByRole,
                "Tints the Gen 2 mattresses by their role like vanilla bed sheets: medical = blue, normal = green, slave = yellow, prisoner = orange. Turn off to keep the plain grey textures. Applies live.");

            top.Gap(8f);
            top.CheckboxLabeled("Heal permanent injuries & scars in Gen 2 beds", ref healPermanent,
                "While a colonist rests in a Gen 2 bed — as an assigned bedroom bed OR during medical rest — old scars, permanent damage and chronic/internal diseases are slowly cured, and the bed also drives down More Injuries' lasting conditions (fractures, stroke, brain damage, paralysis, lung collapse, permanent hearing loss, heart attacks). Works completely on its own — no Luciferium mod required. Tip: assign a scarred colonist to a Gen 2 bed to heal them overnight (keep 'ownable beds' on, below).");
            if (healPermanent)
            {
                top.CheckboxLabeled("   Cooperate with Luciferium / Luci Heals More", ref cooperateWithExternalLuci,
                    "On by default. If the colonist is already on Luciferium (or Luci Heals More / Luciferium Overhaul is regrowing or curing their wounds), the bed leaves scar/chronic curing to that system so the same wound is never healed twice — while still driving down fractures, stroke and other serious conditions those systems ignore. Turn off if you want the beds to out-heal Luciferium.");
            }
            top.Gap(4f);
            top.CheckboxLabeled("Tier beds are ownable (non-medical) by default", ref bedsOwnableByDefault,
                "On by default. The single/double tier beds spawn as ordinary, ownable beds so a scarred colonist can be assigned to sleep in one and heal there — instead of medical beds, which can't be owned and only attract the already-sick. You can still flip any individual bed to Medical for a hospital ward. (Royal and cheat beds are unaffected.) Applies to newly built beds when you close this window.");

            top.Gap(8f);
            top.CheckboxLabeled("Enable cheats", ref enableCheats,
                "Reveals the over-powered options below (free freedom mode).");

            if (enableCheats)
            {
                top.Gap(2f);
                top.CheckboxLabeled("   Build cost = matching vanilla bed cost", ref costNormalBed,
                    "Single -> normal bed, Double -> double bed, Royal -> royal bed.");
                top.CheckboxLabeled("   Build cost = 1 resource (overrides the option above)", ref costOneResource,
                    "Every bed buildable from a single piece of wood/steel/stone.");
                top.CheckboxLabeled("   Construction skill requirement -> 1", ref skillToOne,
                    "Any colonist can build them.");
                top.CheckboxLabeled("   Enable the cheat bed (Archotech Miracle Bed)", ref enableCheatBed,
                    "An absurdly OP bed, buildable from 1 resource, that heals literally everything.");
            }

            top.GapLine();
            if (top.ButtonText("Reset all sliders to defaults"))
            {
                ResetDefaults();
            }
            float usedTop = top.CurHeight;
            top.End();

            int shownTiers = enableCheatBed ? 4 : 3;
            // Measure the real per-tier height so the scroll view always reaches the last tier.
            // DrawTier emits: 1 header label + 5×(label + slider) + 1 gapline. The previous estimate
            // counted each labelled slider as a single 28px row, which under-measured by ~40% and made
            // the Tier-3 (and lower) sliders unreachable unless the cheat bed inflated the view height.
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
            DrawTier(l, 0, "Tier 1 — Herbal Recovery Beds");
            DrawTier(l, 1, "Tier 2 — Robotic Recovery Beds");
            DrawTier(l, 2, "Tier 3 — Cybernetic Recovery Beds");
            if (enableCheatBed)
            {
                DrawTier(l, 3, "Cheat Bed — Archotech Miracle Bed");
            }
            l.End();

            Widgets.EndScrollView();
        }

        private void DrawTier(Listing_Standard l, int i, string header)
        {
            bool cheat = i == 3;
            Text.Font = GameFont.Small;
            l.Label("<b>" + header + "</b>");
            wound[i]      = LabeledSlider(l, "Wound / injury healing", wound[i], 1f, cheat ? 500f : 30f, "x{0:0.0}");
            infection[i]  = LabeledSlider(l, "Infection healing", infection[i], 1f, cheat ? 500f : 30f, "x{0:0.0}");
            immunity[i]   = LabeledSlider(l, "Disease immunity factor", immunity[i], 0.5f, cheat ? 100f : 15f, "x{0:0.00}");
            surgery[i]    = LabeledSlider(l, "Surgery success factor", surgery[i], 1f, cheat ? 20f : 5f, "x{0:0.00}");
            tend[i]       = LabeledSlider(l, "Tend quality bonus", tend[i], 0f, cheat ? 10f : 3f, "+{0:0.00}");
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
