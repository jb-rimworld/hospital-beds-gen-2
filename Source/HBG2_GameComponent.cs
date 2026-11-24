using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // Per-save state. Only one thing so far: whether the first-bed letter has been shown in this game.
    public class HBG2_GameComponent : GameComponent
    {
        private bool firstBedLetterShown;

        public HBG2_GameComponent(Game game) { }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref firstBedLetterShown, "firstBedLetterShown", false);
        }

        // A save made before this component existed already has beds: never raise the letter for it.
        public override void FinalizeInit()
        {
            if (firstBedLetterShown) return;
            var maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                if (HBG2Core.MapHasGen2Bed(maps[i])) { firstBedLetterShown = true; return; }
            }
        }

        public static void NotifyBedBuilt(Building_Bed bed)
        {
            if (bed == null || bed.Faction != Faction.OfPlayer) return;
            if (!HBG2Features.IsOn(HBG2Area.FirstBedLetter)) return;
            var comp = Current.Game?.GetComponent<HBG2_GameComponent>();
            if (comp == null || comp.firstBedLetterShown) return;
            comp.firstBedLetterShown = true;

            // bed.Medical is not set yet at this point (the default is applied after comp spawn), so read the def default.
            bool medicalDefault = bed.def.building != null && bed.def.building.bed_defaultMedical;
            bool rimward = ModsConfig.IsActive("juliusberger.rimward");
            string key = "HBG2.Letter.Body." + (medicalDefault ? "Medical" : "Personal") + (rimward ? ".RimWard" : "");
            Find.LetterStack.ReceiveLetter(
                "HBG2.Letter.Label".Translate(),
                key.Translate(bed.LabelCap),
                LetterDefOf.NeutralEvent,
                new LookTargets(bed));
        }
    }
}
