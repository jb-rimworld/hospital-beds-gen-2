using HospitalBedsGen2;

namespace HospitalBedsGen2
{
    // Switchable feature areas. HBG2Features.IsOn is the ONE place that says whether an area is active, so
    // the settings kit can map one switch per area onto it later without touching any feature code.
    public enum HBG2Area
    {
        BuildMenuGroups,   // four build-menu dropdown groups (Single, Double, Royal, Animal)
        InspectReadout,    // inspect-pane block + info-card rows
        FirstBedLetter,    // one-time letter when the first Gen 2 bed of a game is built
        RoleColour,        // mattress tint by role
        NewBedsMedical,    // new single/double beds start as medical (ward) beds
        PermanentCure,     // slow cure of scars / permanent injuries in Gen 2 beds
        WidenedRecovery    // also speed up drug / poisoning recovery (off = deny list active)
    }

    public static class HBG2Features
    {
        // Set false when the dropdown helper patch could not be applied. Without that patch a dropdown would
        // skip the material menu of our (stuff-made) beds, so the groups are then switched off entirely.
        public static bool DropdownPatchOk = true;

        public static bool IsOn(HBG2Area area)
        {
            HBG2Settings s = HBG2Mod.Settings;
            if (s == null) return DefaultOn(area);
            switch (area)
            {
                case HBG2Area.BuildMenuGroups: return s.buildMenuGroups && DropdownPatchOk;
                case HBG2Area.InspectReadout: return s.inspectReadout;
                case HBG2Area.FirstBedLetter: return s.firstBedLetter;
                case HBG2Area.RoleColour: return s.colourBedsByRole;
                case HBG2Area.NewBedsMedical: return s.newBedsStartMedical;
                case HBG2Area.PermanentCure: return s.HealPermanentActive;
                case HBG2Area.WidenedRecovery: return s.speedUpDrugAndPoisonRecovery;
                default: return true;
            }
        }

        private static bool DefaultOn(HBG2Area area)
        {
            return area != HBG2Area.PermanentCure && area != HBG2Area.WidenedRecovery;
        }
    }
}
