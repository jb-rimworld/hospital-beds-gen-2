using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // Added to every Gen 2 bed (human and animal) from XML. Does three things and nothing else:
    //   * inspect pane block: tier, the factors that apply right now, personal/medical mode, who is healing;
    //   * info-card rows (wound healing, infection healing, permanent-injury cure) for built and unbuilt beds;
    //   * raises the first-bed letter once per game.
    // No Harmony involved. All text comes from Languages/*/Keyed (HBG2.Inspect.*, HBG2.Stat.*).
    public class CompProperties_HBG2Info : CompProperties
    {
        public CompProperties_HBG2Info()
        {
            compClass = typeof(CompHBG2Info);
        }

        public override IEnumerable<StatDrawEntry> SpecialDisplayStats(StatRequest req)
        {
            foreach (StatDrawEntry e in base.SpecialDisplayStats(req)) yield return e;

            if (!HBG2Features.IsOn(HBG2Area.InspectReadout)) yield break;
            ThingDef def = req.Def as ThingDef;
            if (def == null || !HBG2Core.IsGen2Bed(def)) yield break;

            float quality = 1f;
            string qualityNote = "";
            if (req.HasThing && req.Thing is Building_Bed bed)
            {
                quality = HBG2Core.QualityMult(bed);
                if (bed.TryGetQuality(out QualityCategory qc) && quality != 1f)
                {
                    qualityNote = "\n\n" + "HBG2.Stat.QualityNote".Translate(qc.GetLabel(), quality.ToString("0.00"));
                }
            }

            float wound = HBG2Core.WoundFactor(def, quality);
            float infection = HBG2Core.InfectionFactor(def, quality);
            bool cheat = def.GetModExtension<HBG2BedExtension>()?.isCheatBed == true;
            bool permanent = cheat ? HBG2Features.HealingOn && HBG2Features.MiracleWorks : HBG2Features.IsOn(HBG2Area.PermanentCure);

            yield return new StatDrawEntry(StatCategoryDefOf.Building,
                "HBG2.Stat.Wound".Translate(), "x" + wound.ToString("0.0"),
                "HBG2.Stat.Wound.Desc".Translate() + qualityNote, 4100);
            yield return new StatDrawEntry(StatCategoryDefOf.Building,
                "HBG2.Stat.Infection".Translate(), "x" + infection.ToString("0.0"),
                "HBG2.Stat.Infection.Desc".Translate() + qualityNote, 4099);
            yield return new StatDrawEntry(StatCategoryDefOf.Building,
                "HBG2.Stat.Permanent".Translate(),
                (permanent ? "HBG2.Stat.On" : "HBG2.Stat.Off").Translate().ToString(),
                (cheat ? "HBG2.Stat.Permanent.DescCheat" : "HBG2.Stat.Permanent.Desc").Translate(), 4098);
        }
    }

    public class CompHBG2Info : ThingComp
    {
        private Building_Bed Bed => parent as Building_Bed;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!respawningAfterLoad && Bed != null) HBG2SaveData.NotifyBedBuilt(Bed);
        }

        public override string CompInspectStringExtra()
        {
            Building_Bed bed = Bed;
            if (bed == null || !HBG2Features.IsOn(HBG2Area.InspectReadout)) return null;

            var sb = new StringBuilder();
            sb.Append("HBG2.Inspect.Header".Translate(HBG2Core.TierLabel(bed.def)));

            float quality = HBG2Core.QualityMult(bed);
            string line = "HBG2.Inspect.Factors".Translate(
                HBG2Core.WoundFactor(bed).ToString("0.0"), HBG2Core.InfectionFactor(bed).ToString("0.0"));
            if (quality != 1f && bed.TryGetQuality(out QualityCategory qc))
            {
                line += " " + "HBG2.Inspect.QualityIncluded".Translate(qc.GetLabel(), quality.ToString("0.00"));
            }
            sb.AppendInNewLine(line);

            sb.AppendInNewLine((bed.Medical ? "HBG2.Inspect.ModeMedical" : "HBG2.Inspect.ModePersonal").Translate().ToString());

            string now = HealingNow(bed);
            if (now != null) sb.AppendInNewLine(now);
            return sb.ToString();
        }

        // "Healing now: Mia (3 injuries, 1 infection)" for every occupant that has something to heal.
        private static string HealingNow(Building_Bed bed)
        {
            if (!bed.Spawned) return null;
            var parts = new List<string>();
            foreach (Pawn pawn in bed.CurOccupants)
            {
                if (pawn?.health?.hediffSet == null) continue;
                int injuries = 0, infections = 0;
                var hs = pawn.health.hediffSet.hediffs;
                for (int i = 0; i < hs.Count; i++)
                {
                    Hediff h = hs[i];
                    if (HBG2Core.IsWoundInfection(h)) infections++;
                    else if (h is Hediff_Injury && !h.IsPermanent()) injuries++;
                }
                if (injuries == 0 && infections == 0) continue;
                parts.Add("HBG2.Inspect.Patient".Translate(pawn.LabelShortCap, injuries, infections).ToString());
            }
            if (parts.Count == 0) return null;
            return "HBG2.Inspect.HealingNow".Translate(string.Join("; ", parts)).ToString();
        }
    }
}
