using RimWorld;
using Verse;

namespace HospitalBedsGen2
{
    // Visibility and placement gate for Gen 2 beds (XML: HBG2_HumanBedBase, HBG2_AnimalBedBase) and the vanilla hospital bed
    // (Common/Patches/HospitalBedGate.xml). Hides a bed from the build menu and refuses a new blueprint while its area is off
    // (Beds section off, cheats off, vanilla bed hidden). No architect rebuild is needed, chosen materials are kept, and a
    // minified bed can always be reinstalled. HBG2Features.MayBuild holds the rule.
    public class PlaceWorker_HBG2Gate : PlaceWorker
    {
        public override bool IsBuildDesignatorVisible(BuildableDef def) => HBG2Features.MayBuild(def);

        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            if (thing != null) return true;                                   // reinstalling a minified bed
            if (HBG2Features.MayBuild(checkingDef)) return true;
            return "HBG2.Gate.Off".Translate();
        }
    }
}
