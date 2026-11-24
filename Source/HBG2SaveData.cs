using JBFramework;
using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // Per-save data, stored inside JB Framework's game component (node juliusberger.hospitalbedsgen2): removing the mod leaves no
    // missing-class error. Only one fact so far: whether the first-bed letter has been shown in this game.
    internal static class HBG2SaveData
    {
        internal static bool firstBedLetterShown;

        internal static void Reset() { firstBedLetterShown = false; HBG2_HealMapComponent.ResetAll(); }

        internal static void Expose() => Scribe_Values.Look(ref firstBedLetterShown, "firstBedLetterShown", false, true);   // forceSave: an empty node would read as "no data"

        // A save that met the mod for the first time (1.x, or added mid-game) and already has Gen 2 beds never gets the letter.
        internal static void OnGameReady(bool joinedExistingSave)
        {
            if (firstBedLetterShown || !joinedExistingSave) return;
            var maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
                if (HBG2Core.MapHasGen2Bed(maps[i])) { firstBedLetterShown = true; return; }
        }

        // RimWard replaces the Medical toggle with one "Use: Colonist / Guest / Patient" button only together with Hearth & Harbor
        // (their shared bed protocol). Without H&H, RimWard shows the vanilla Medical toggle plus its own Hospital toggle.
        internal static bool UseButtonShown => KitDetect.IsActive("juliusberger.rimward") && KitHearth.HearthHarbor;

        internal static bool NewSinglesStartMedical => HBG2Features.IsOn(HBG2Area.NewBedsMedical);

        internal static void NotifyBedBuilt(Building_Bed bed)
        {
            if (bed == null || bed.Faction != Faction.OfPlayer || Current.Game == null) return;
            if (!HBG2Features.IsOn(HBG2Area.FirstBedLetter) || firstBedLetterShown) return;
            firstBedLetterShown = true;

            // The letter explains how single and double beds start, whatever the first bed is (a royal bed starts personal, an
            // animal bed always medical): so it follows the setting, not this bed's own default.
            bool medicalDefault = NewSinglesStartMedical;
            bool rimward = UseButtonShown;
            string key = "HBG2.Letter.Body." + (medicalDefault ? "Medical" : "Personal") + (rimward ? ".RimWard" : "");
            Find.LetterStack.ReceiveLetter("HBG2.Letter.Label".Translate(), key.Translate(bed.LabelCap), LetterDefOf.NeutralEvent, new LookTargets(bed));
        }
    }

    internal static class HBG2Diagnosis
    {
        internal static System.Collections.Generic.IEnumerable<string> Lines()
        {
            yield return "Gen 2 bed defs: " + HBG2Core.BedDefs.Count + ", material menu patch of the framework: " + (HBG2Features.MaterialMenuPatched ? "applied" : "MISSING (build-menu groups forced off)");
            yield return "Build-menu groups: " + (HBG2Features.IsOn(HBG2Area.BuildMenuGroups) ? "on" : "off") + ", vanilla hospital bed buildable: " + HBG2Features.MayBuild(DefDatabase<ThingDef>.GetNamedSilentFail("HospitalBed"));
            if (Current.ProgramState == ProgramState.Playing && Find.Maps != null)
            {
                int beds = 0;
                foreach (var m in Find.Maps) foreach (var d in HBG2Core.BedDefs) beds += m.listerThings.ThingsOfDef(d).Count;
                yield return "Gen 2 beds in this game: " + beds + ", first-bed letter shown: " + HBG2SaveData.firstBedLetterShown + ", heal scans with beds so far: " + HBG2_HealMapComponent.ScansWithBeds;
            }
        }
    }
}
