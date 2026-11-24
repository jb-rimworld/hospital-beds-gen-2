using Verse;

namespace HospitalBedsGen2
{
    // Form factor of a Gen2 bed - drives which "normal bed cost" the cheat falls back to.
    public enum HBG2Form
    {
        Single,
        Double,
        Royal,
        Animal,
        Cheat
    }

    // Marks a ThingDef as a Hospital Beds Gen 2 bed and records its tier + form factor.
    // The actual healing magnitudes live in mod settings (keyed by tier) so the player can tune them.
    public class HBG2BedExtension : DefModExtension
    {
        // 1 = Herbal, 2 = Robotic, 3 = Cybernetic, 99 = Cheat bed.
        public int tier = 1;

        public HBG2Form form = HBG2Form.Single;

        // Cheat bed gets every healing feature unconditionally (limb regrow, MIFB cardiac unlock, etc.).
        public bool isCheatBed = false;
    }
}
