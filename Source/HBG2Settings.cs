using JBFramework;
using Verse;

namespace HospitalBedsGen2
{
    // The settings class keeps its pre-framework name (RimWorld finds the settings object by it). Every old field became a
    // registration with .Legacy("<old field>"); the framework migrates the old file once (backup *.pre-kit).
    public sealed class HBG2Settings : KitSettingsBase
    {
        // Tier index: 0 = Herbal (1), 1 = Robotic (2), 2 = Cybernetic (3), 3 = Archotech miracle bed (99).
        public const int TierCount = 4;
        internal static readonly string[] TierNames = { "Herbal", "Robotic", "Cybernetic", "Archotech" };

        // Sections (storage keys: never rename).
        public const string Healing = "healing", Beds = "beds", Cheats = "cheats";

        // Keys (storage keys: never rename).
        public const string ShowCheats = "hbg2.showCheats";
        public const string OffStopsWorking = "hbg2.offStopsWorking";
        public const string HealPermanent = "hbg2.healPermanent";
        public const string CooperateLuci = "hbg2.cooperateLuci";
        public const string WidenedRecovery = "hbg2.speedUpDrugRecovery";
        public const string CureParasites = "hbg2.cureParasites";
        public const string CureDiseases = "hbg2.cureDiseases";
        public const string CureModded = "hbg2.cureModded";
        public const string HealMessages = "hbg2.healMessages";
        public const string BuildMenuGroups = "hbg2.buildMenuGroups";
        public const string HideVanillaBed = "hbg2.hideVanillaHospitalBed";
        public const string NewBedsMedical = "hbg2.newBedsMedical";
        public const string ColourByRole = "hbg2.colourByRole";
        public const string InspectReadout = "hbg2.inspectReadout";
        public const string FirstBedLetter = "hbg2.firstBedLetter";
        public const string CostNormalBed = "hbg2.costNormalBed";
        public const string CostOneResource = "hbg2.costOneResource";
        public const string SkillToOne = "hbg2.skillToOne";
        public const string CheatBed = "hbg2.cheatBed";
        // registered by KitResearch.Register (key = lower-case ShortId + ".researchMode"); here only so tests and code can name it
        public const string ResearchMode = "hbg2.researchMode";

        public static string WoundKey(int i) => "hbg2.wound" + TierNames[i];
        public static string InfectionKey(int i) => "hbg2.infection" + TierNames[i];
        public static string ImmunityKey(int i) => "hbg2.immunity" + TierNames[i];
        public static string SurgeryKey(int i) => "hbg2.surgery" + TierNames[i];
        public static string TendKey(int i) => "hbg2.tend" + TierNames[i];

        // Every field the 1.x settings class wrote (HBG2Mod.ExposeData before 2.0). Each one is migrated: by a .Legacy() registration,
        // or (luciHealPermanent) in ExposeExtra. The suite hbg2.migration checks this list against the registrations.
        internal static readonly string[] OldFields =
        {
            "wound0", "wound1", "wound2", "wound3", "infection0", "infection1", "infection2", "infection3",
            "immunity0", "immunity1", "immunity2", "immunity3", "surgery0", "surgery1", "surgery2", "surgery3",
            "tend0", "tend1", "tend2", "tend3", "disableVanillaHospitalBed", "colourBedsByRole", "healPermanent",
            "cooperateWithExternalLuci", "bedsOwnableByDefault", "enableCheats", "costNormalBed", "costOneResource", "skillToOne",
            "luciHealPermanent", "enableCheatBed",
        };
        internal const string OldFieldPromotedInExposeExtra = "luciHealPermanent";

        // Defaults (the shipped values of 1.x; nobody's colony changes behaviour).
        internal static readonly float[] DWound = { 3f, 9f, 15f, 100f };
        internal static readonly float[] DInfection = { 2f, 5f, 10f, 100f };
        internal static readonly float[] DImmunity = { 2f, 3f, 5f, 50f };
        internal static readonly float[] DSurgery = { 1.15f, 1.30f, 1.50f, 10f };
        internal static readonly float[] DTend = { 0.15f, 0.30f, 0.50f, 5f };

        public static int IndexForTier(int tier) => tier >= 99 ? 3 : UnityEngine.Mathf.Clamp(tier - 1, 0, 2);

        // Old field "luciHealPermanent" (the buried cheat-drawer toggle of 1.0) is an alias of healPermanent: a setting can carry
        // one legacy field only, so it is read here once and promoted. It is never written again.
        protected override void ExposeExtra()
        {
            if (Scribe.mode != LoadSaveMode.LoadingVars) return;
            string raw = null;
            Scribe_Values.Look(ref raw, "luciHealPermanent");
            if (raw != null && bool.TryParse(raw.Trim(), out bool on) && on) Kit?.Template?.Set(HealPermanent, true);
        }

        internal static void Register(KitRegistry r)
        {
            KitMod kit = r.Kit;

            // ---- sections: the areas a player switches as a whole -------------------------------------------------------------
            r.Section(Healing, "Healing",
                "Gen 2 beds heal wounds, infections and diseases faster and can cure old scars. Off: Gen 2 beds heal like a vanilla hospital bed.");
            r.Section(Beds, "Beds",
                "The beds in the build menu, how new beds start, colours, the inspect readout and the first-bed letter. Off: no new Gen 2 beds can be placed; built ones keep healing.")
                // "Prepare for removal": Gen 2 beds are things of this mod's defs, the one thing of ours a save holds. Every one goes (placed,
                // minified, blueprints, frames, carried, in caravans); placed beds drop their materials like a deconstruction.
                .WithRemoval(rep => HBG2Removal.Prepare(rep, kit));
            r.Section(Cheats, "Cheats",
                "Cheaper or easier building and the Archotech miracle bed. Off: the cheats stop; miracle beds already built keep working unless switched-off sections also stop working.")
                .AvailableWhen(() => kit.GetBool(ShowCheats), "Hidden. Tick \"Show cheat options\" on the General page.");

            // ---- General ---------------------------------------------------------------------------------------------------------
            r.Bool(KitMod.Core, ShowCheats, false, "Show cheat options",
                "Shows the Cheats section with cheaper building, construction skill 1 and the Archotech miracle bed.")
                .InGroup("Options").Legacy("enableCheats");
            r.Bool(KitMod.Core, OffStopsWorking, false, "Switched-off sections also stop working",
                "Off: a switched-off section adds nothing new, but beds already built keep their colours, readout and miracle powers. On: those stop as well.")
                .InGroup("Options");

            // Research: off by default (the beds need nothing that fits the colony's tech level); the player can switch the vanilla
            // projects back on. Part of the framework (KitResearch, API level 5), independent of presets and difficulty. Only our beds.
            KitResearch.Register(r, d => d is ThingDef td && HBG2Core.BedDefs.Contains(td));

            // ---- Healing ---------------------------------------------------------------------------------------------------------
            string[] groups = { "Herbal beds (tier 1)", "Robotic beds (tier 2)", "Cybernetic beds (tier 3)" };
            for (int i = 0; i < 3; i++) RegisterTier(r, Healing, i, groups[i], 30f, 15f, 5f, 3f, 100f, 50f, 10f, 5f);

            r.Bool(Healing, HealPermanent, false, "Cure old scars and permanent injuries",
                "While a colonist rests in a Gen 2 bed, scars, permanent damage and chronic diseases are slowly cured, and lasting conditions such as fractures or strokes are driven down.")
                .InGroup("Scars and permanent injuries").Legacy("healPermanent");
            r.Bool(Healing, CooperateLuci, true, "Leave scars to Luciferium",
                "If the colonist is already on Luciferium (or Luci Heals More / Luciferium Overhaul heals them), the bed leaves scars and chronic diseases to the drug so nothing is healed twice.")
                .InGroup("Scars and permanent injuries").Legacy("cooperateWithExternalLuci");
            r.Bool(Healing, CureParasites, true, "Cure gut worms and muscle parasites",
                "Gen 2 beds clear parasites (gut worms, muscle parasites and modded ones of that kind) that only tending ends: each scan has a chance, faster with the bed's wound factor. Needs no Luciferium edition.")
                .InGroup("Illnesses and emergencies");
            r.Bool(Healing, CureDiseases, true, "Cure illnesses and emergencies outright",
                "Only with \"Cure old scars and permanent injuries\" on, and always in the miracle bed: flu, plague, malaria, mechanites, heart attacks, blood loss, chemical damage and similar conditions are driven down and cured, whatever the source. Anaesthesia, addictions, implants, pregnancy and life support are never touched.")
                .InGroup("Illnesses and emergencies");
            r.Bool(Healing, CureModded, true, "Also cure conditions from other mods",
                "Extends the setting above to hediffs of other mods that the shared classifier recognises as emergencies or self-limiting (More Injuries and the like). Off: only vanilla and official expansions.")
                .InGroup("Illnesses and emergencies");
            r.Bool(Healing, WidenedRecovery, false, "Also speed up drug and poisoning recovery",
                "Also speeds up recovery from overdose, food poisoning, starvation, drug tolerance and addiction. Anaesthesia, lactation and drug highs are never sped up.")
                .InGroup("What the bed speeds up").Legacy("speedUpDrugAndPoisonRecovery");

            r.Enum(Healing, HealMessages, HBG2HealMessageMode.OneHourApart, "Heal messages",
                "When the bed reports cured scars: never, as one summary per colonist and hour, or one message per scar.")
                .InGroup("Scars and permanent injuries");

            // ---- Beds ------------------------------------------------------------------------------------------------------------
            r.Bool(Beds, BuildMenuGroups, true, "Group beds in the build menu",
                "Four build-menu buttons (Single, Double, Royal, Animal) instead of one button per bed; tier and material are picked in the menus that open.")
                .InGroup("Build menu").Legacy("buildMenuGroups");
            r.Bool(Beds, HideVanillaBed, true, "Hide the vanilla hospital bed",
                "Removes the base-game hospital bed from the build menu, since Gen 2 beds replace it; beds already placed stay, and the research project stays because vitals monitors need it.")
                .InGroup("Build menu").Legacy("disableVanillaHospitalBed");
            r.Bool(Beds, NewBedsMedical, true, "New single and double beds start as ward beds",
                "Newly built single and double Gen 2 beds are medical beds (patients only, nobody owns them); off, they start as personal beds. Existing beds never change.")
                .InGroup("New beds").LegacyInverted("bedsOwnableByDefault");   // 1.x "Tier beds are ownable by default" (default on) is the inverse
            r.Bool(Beds, ColourByRole, true, "Colour beds by role",
                "Tints Gen 2 mattresses like vanilla bed sheets: medical blue, normal green, slave yellow, prisoner orange.")
                .InGroup("Look and information").Legacy("colourBedsByRole");
            r.Bool(Beds, InspectReadout, true, "Show what the bed does",
                "Adds the healing factors, the bed mode and who is healing right now to the inspect pane, and three rows to the info card.")
                .InGroup("Look and information").Legacy("inspectReadout");
            r.Bool(Beds, FirstBedLetter, true, "Explain beds once (letter)",
                "Sends one letter per game when the first Gen 2 bed is built, explaining personal beds and ward beds.")
                .InGroup("Look and information").Legacy("firstBedLetter");

            // ---- Cheats ----------------------------------------------------------------------------------------------------------
            r.Bool(Cheats, CostNormalBed, false, "Build cost of the matching vanilla bed",
                "Each Gen 2 bed costs what the matching vanilla bed costs: single as a bed, double as a double bed, royal as a royal bed, animal as an animal bed.")
                .InGroup("Building").Legacy("costNormalBed");
            r.Bool(Cheats, CostOneResource, false, "Build cost of one resource",
                "Every Gen 2 bed is built from a single unit of its material; wins over the vanilla-bed cost above.")
                .InGroup("Building").Legacy("costOneResource");
            r.Bool(Cheats, SkillToOne, false, "Construction skill 1",
                "Any colonist can build every Gen 2 bed.")
                .InGroup("Building").Legacy("skillToOne");
            r.Bool(Cheats, CheatBed, false, "Archotech miracle bed",
                "Adds the Archotech miracle bed (single and royal double): one unit of material, no research, cures everything including lost limbs.")
                .InGroup("Archotech miracle bed").Legacy("enableCheatBed");
            RegisterTier(r, Cheats, 3, "Archotech miracle bed", 500f, 100f, 20f, 10f, 1000f, 200f, 50f, 20f);

            // ---- presets: healing strength only ------------------------------------------------------------------------------
            r.Preset("standard", "Standard", "The shipped healing values of every tier.", p => SetTiers(p, DWound, DInfection, DImmunity, DSurgery, DTend));
            r.Preset("gentle", "Gentle", "Closer to vanilla: Gen 2 beds help, but a bad wound still takes days.", p => SetTiers(p,
                new[] { 1.5f, 3f, 5f }, new[] { 1.5f, 2.5f, 4f }, new[] { 1.2f, 1.5f, 2f }, new[] { 1.05f, 1.15f, 1.25f }, new[] { 0.05f, 0.15f, 0.25f }));
            r.Preset("strong", "Strong", "Fast regeneration: a colonist is back on their feet the next morning.", p => SetTiers(p,
                new[] { 6f, 18f, 30f }, new[] { 4f, 10f, 20f }, new[] { 3f, 5f, 8f }, new[] { 1.3f, 1.6f, 2f }, new[] { 0.3f, 0.6f, 1f }));

            // ---- compatibility (soft: every integration works by itself when the other mod or DLC is there) --------------------
            r.Compat("Royalty", "ludeon.rimworld.royalty", "Royal Gen 2 beds and the miracle double bed count as royal beds for titled colonists.");
            r.Compat("Ideology", "ludeon.rimworld.ideology", "Gen 2 human beds link to a sleep accelerator, like the vanilla hospital bed.");
            r.Compat("Biotech", "ludeon.rimworld.biotech", "Births in a Gen 2 bed get a ritual quality bonus; lactation is never sped up.")
                .HealthyWhen(() => !HBG2Core.MayAccelerateRecovery(DefDatabase<HediffDef>.GetNamedSilentFail("Lactating")));
            r.Compat("RimWard", "juliusberger.rimward", "Gen 2 beds work as RimWard hospital beds; with Hearth & Harbor the first-bed letter names the shared Use button; anaesthesia lasts exactly as long as in a vanilla bed.")
                .HealthyWhen(() => !HBG2Core.MayAccelerateRecovery(DefDatabase<HediffDef>.GetNamedSilentFail("Anesthetic")));
            r.Compat("Luciferium Overhaul", "juliusberger00.luciferiumoverhaul", "Scar curing waits while Luciferium heals the colonist (Healing, \"Leave scars to Luciferium\"); regrowing limbs are never touched.");
            r.Compat("Luci Heals More", "svcbot.lhm", "Scar curing waits while Luciferium heals the colonist (Healing, \"Leave scars to Luciferium\"); regrowing limbs are never touched.");
            r.Compat("More Injuries (Continued)", "th3fr3d.extendedinjuries", "Fractures, concussions and other self-healing conditions mend faster; brain damage is cured with the scar setting.");
            r.Compat("More Injuries: Organ Failure", "wenders.moreinjuries.organbridge", "Organ failure recovers faster; the miracle bed clears cardiac-arrest locks.");
            r.Compat("Quality Factors", "rsev.qualityfactors", "Bed quality scales the healing factors further.")
                .HealthyWhenType("QualityFactors.QualityFactorsMod")      // QF's own assembly is loaded (its Mod class, QF source 1.5)
                .HealthyWhen(() => HBG2Core.QualityScalingIntact);        // and our stat still carries the quality part QF rewrites
            r.Compat("Vanilla Factions Expanded - Empire", "oskarpotocki.vfe.empire", "Royal Gen 2 beds count as royal beds for its titles too.");
            KitKnown.Declare(kit, KitTags.ChangesMedical);

            // ---- the material menu after a pick from one of the four dropdowns (framework's shared patch) ------------------------
            KitMaterialMenu.AfterDropdownPick(kit, d => d.MadeFromStuff && HBG2Core.IsGen2Bed(d));
        }

        static void RegisterTier(KitRegistry r, string section, int i, string group, float woundMax, float immunityMax, float surgeryMax, float tendMax,
            float woundHard, float immunityHard, float surgeryHard, float tendHard)
        {
            string tier = i == 3 ? "miracle" : TierNames[i].ToLowerInvariant();
            r.Float(section, WoundKey(i), DWound[i], 1f, woundMax, "Wound healing (" + tier + ")",
                "How many times faster injuries heal in a " + tier + " bed, before the bed quality factor.")
                .InGroup(group).HardLimits(1f, woundHard).WithStep(0.1f).Legacy("wound" + i);
            r.Float(section, InfectionKey(i), DInfection[i], 1f, woundMax, "Infection healing (" + tier + ")",
                "How many times faster wound infections clear in a " + tier + " bed, before the bed quality factor.")
                .InGroup(group).HardLimits(1f, woundHard).WithStep(0.1f).Legacy("infection" + i);
            r.Float(section, ImmunityKey(i), DImmunity[i], 0.5f, immunityMax, "Disease immunity (" + tier + ")",
                "Immunity gain speed factor of a " + tier + " bed against diseases such as plague, flu or malaria.")
                .InGroup(group).HardLimits(0.5f, immunityHard).WithStep(0.05f).Legacy("immunity" + i);
            r.Float(section, SurgeryKey(i), DSurgery[i], 1f, surgeryMax, "Surgery success (" + tier + ")",
                "Surgery success chance factor of a " + tier + " bed; vanilla still caps the final chance.")
                .InGroup(group).HardLimits(1f, surgeryHard).WithStep(0.01f).Legacy("surgery" + i);
            r.Float(section, TendKey(i), DTend[i], 0f, tendMax, "Tend quality bonus (" + tier + ")",
                "Added to the tend quality of every treatment given in a " + tier + " bed.")
                .InGroup(group).HardLimits(0f, tendHard).WithStep(0.01f).Legacy("tend" + i);
        }

        static void SetTiers(KitProfile p, float[] w, float[] inf, float[] imm, float[] sur, float[] tend)
        {
            for (int i = 0; i < 3; i++)
            {
                p.Set(WoundKey(i), w[i]); p.Set(InfectionKey(i), inf[i]); p.Set(ImmunityKey(i), imm[i]);
                p.Set(SurgeryKey(i), sur[i]); p.Set(TendKey(i), tend[i]);
            }
        }
    }
}
