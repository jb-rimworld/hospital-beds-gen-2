using System;
using HarmonyLib;
using Verse;

namespace HospitalBedsGen2
{
    [StaticConstructorOnStartup]
    public static class HarmonyInit
    {
        static HarmonyInit()
        {
            var h = new Harmony("juliusberger.hospitalbedsgen2");

            // Patch each class independently so one failure can't disable the rest.
            SafePatch(h, typeof(Patch_Hediff_Injury_Heal));
            SafePatch(h, typeof(Patch_HediffComp_SeverityPerDay));
            SafePatch(h, typeof(Patch_BedDrawColor));

            try
            {
                DefMutator.ApplyAll();
            }
            catch (Exception e)
            {
                Log.Error("[HospitalBedsGen2] Applying def mutations failed: " + e);
            }
        }

        private static void SafePatch(Harmony h, Type patchClass)
        {
            try
            {
                h.CreateClassProcessor(patchClass).Patch();
            }
            catch (Exception e)
            {
                Log.Error("[HospitalBedsGen2] Failed to apply patch " + patchClass.Name + ": " + e);
            }
        }
    }
}
