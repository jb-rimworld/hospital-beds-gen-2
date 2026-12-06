using System.Collections.Generic;
using JBFramework;
using UnityEngine;
using Verse;

namespace HospitalBedsGen2
{
    // The mod class. Its type name names the settings file (Mod_<folder>_HBG2Mod.xml): never rename it.
    // Settings are global (one set for every game): healing strength is a property of the beds, not of a colony.
    public sealed class HBG2Mod : KitModBase
    {
        public HBG2Mod(ModContentPack content) : base(content, new KitInfo
        {
            Name = "Hospital Beds Gen 2",
            ShortId = "HBG2",
            KeyPrefix = "HBG2",
            Version = "2.2.0",
            PerSave = false,
            WorkshopId = "3819558164",
            Url = "https://github.com/jb-rimworld/hospital-beds-gen-2",
            LicenseLine = "MIT",
            Theme = new KitTheme
            {
                Accent = new Color(0.42f, 0.74f, 0.86f),   // ward blue, the colour of a medical bed sheet
                MarkTex = "UI/HBG2/Mark",
            },
        }) { }

        protected override void Register(KitRegistry r)
        {
            HBG2Settings.Register(r);
            // Per-save and per-map state lives in the framework's components: a save names no class of this mod.
            r.SaveData(HBG2SaveData.Expose, HBG2SaveData.Reset);
            r.MapData(null, HBG2HealScan.ForgetMap);              // nothing saved per map; the reset forgets the scan's countdowns
            r.LegacyComponent(typeof(HBG2_HealMapComponent));    // in every map of a 1.x save (no fields): read, never written again
        }

        // The heal scan (wound infections, scar cure, miracle bed), every map every 200 ticks.
        protected override void OnTick(int ticksGame) => HBG2HealScan.Tick();

        protected override void OnDefsLoaded()
        {
            HBG2Core.EnsureInit();
            DefMutator.ApplyAll();
        }

        // Every change re-applies the def side (stats, costs, skill, new-bed mode, build menu). Cheap: it only writes what changed.
        protected override void OnSettingsChanged(string key) => DefMutator.ApplyAll();

        protected override void OnGameStarted() => HBG2SaveData.OnGameReady(false);

        protected override void OnGameLoaded(bool joinedExistingSave) => HBG2SaveData.OnGameReady(joinedExistingSave);


        protected override IEnumerable<string> Diagnosis() => HBG2Diagnosis.Lines();
    }
}
