# Hospital Beds Gen 2 — dev notes

Source: https://github.com/jb-rimworld/hospital-beds-gen-2 (MIT, see `LICENSE`). Steam Workshop: 3819558164. Needs Harmony and
JB Framework 1.4 or later (API level 5: `KitHealth`, `KitResearch`) on RimWorld 1.7 and 1.6 (1.6: the same source built against Krafs.Rimworld.Ref 1.6.4871, compile-only, best effort).
When JB Framework is missing, the game offers to install it: without the framework only a tiny guard assembly loads (`Guard/`,
`LoadFolders.xml` gates every other folder on `juliusberger.jbframework`), and one window at the main menu offers the install and a restart.

Spiritual successor to "Fast regen" (DaLLaN, workshop 943925765), rebuilt as a Harmony mod so the
healing is **guaranteed by code** instead of being a stat other mods dilute.

## Bed roster (13 ThingDefs)

| Tier | Single | Double | Royal double | Animal |
|---|---|---|---|---|
| 1 Herbal (Medieval) | `HBG2_BedHerbal` | `HBG2_BedHerbalDouble` | `HBG2_BedHerbalRoyal` | `HBG2_AnimalHerbal` |
| 2 Robotic (Industrial) | `HBG2_BedRobotic` | `HBG2_BedRoboticDouble` | `HBG2_BedRoboticRoyal` | `HBG2_AnimalRobotic` |
| 3 Cybernetic (Spacer) | `HBG2_BedCyber` | `HBG2_BedCyberDouble` | `HBG2_BedCyberRoyal` | `HBG2_AnimalCyber` |
| Cheat | `HBG2_CheatBed` (hidden unless enabled) | `HBG2_CheatBedDouble` (royal double, hidden unless enabled) | | |

Each bed carries `HBG2BedExtension { tier, form, isCheatBed }`. Settings are keyed by **tier**
(1/2/3/cheat); double & royal share their tier's factors (only size/cost/comfort differ).

**Research / availability (2.2.0):** since 2.2.0 the default is *no research*: `KitResearch.Register` (framework API level 5,
setting `hbg2.researchMode`: Tech level / Research, on the General page, no preset touches it) removes the prerequisites of our 12 beds
when they fit the colony's tech level (`KitDefEdits` group `researchgate`; the description-note group `research` is separate). Research
mode restores the original gate on **vanilla** research — Herbal = `ComplexFurniture`,
Robotic = `MicroelectronicsBasics`, Cyber = `Fabrication` (set on the tier-base abstracts + the animal beds);
the cheat beds have no research (available as soon as enabled). The old per-mod research projects
(`HBG2_HerbalBeds/RoboticBeds/CyberBeds`, the "Fast Regen" tree) were removed. The vanilla `HospitalBed` is
hidden from the build menu by default (setting `hbg2.hideVanillaHospitalBed`) through `PlaceWorker_HBG2Gate`
(`Common/Patches/HospitalBedGate.xml`); the same gate hides cheat beds and, with the Beds section off, every Gen 2 bed.
No architect category is rebuilt for that (only the build-menu grouping switch rebuilds Furniture).

## How each healing aspect is delivered

- **Wounds/injuries 3/9/15×** — `Patch_Hediff_Injury_Heal` prefix multiplies the natural-heal `amount`
  by `WoundFactor = hbg2.wound<Tier> × bedQuality` (1 while the Healing section is off). This is the **sole** wound multiplier;
  `bed_healPerDay` stays at the vanilla hospital baseline of `10` so the realized factor equals the slider
  (no double-count). Covers vanilla + every More Injuries `InjuryBase` hediff for free.
- **More Injuries self-healers** — `Patch_HediffComp_SeverityPerDay` postfix multiplies only the
  **negative** (healing) delta of that comp, so worsening/lethal conditions are never accelerated.
- **Organ Failure** — handled transitively: we heal the organ-part injury faster → MIFB's failure hediff
  derives its severity from part health and auto-removes. No MIFB dependency.
- **Infections 2/5/10×** — `HBG2HealScan` (every map every 200 ticks, driven by `HBG2Mod.OnTick`) pushes `WoundInfection` (+derived) severity down by
  `infectionFactor × 0.7/day`. General diseases stay moderate via the `ImmunityGainSpeedFactor` stat.
- **Surgery / tend / immunity** — vanilla bed stats (`SurgerySuccessChanceFactor`,
  `MedicalTendQualityOffset`, `ImmunityGainSpeedFactor`), set per tier by `DefMutator` from the sliders.
- **Quality scaling + Quality Factors compat** — custom Building StatDef `HBG2_HealRateFactor` carries a
  `StatPart_Quality`, so the code factors (wound/infection) scale with quality natively (Legendary ≈ 2×).
  Vanilla `SurgerySuccessChanceFactor`/`BedRestEffectiveness` also have native quality scaling;
  `ImmunityGainSpeedFactor`/`MedicalTendQualityOffset` do **not**. Quality Factors auto-discovers any stat
  with a `StatPart_Quality` and amplifies it **on top** — this is intentional (the user wants Legendary beds
  to get even crazier with QF), so wound/infection effectively double-scale when QF is installed. The
  advertised 3/9/15 are the **normal-quality** values.
- **Permanent-injury cheat (Luciferium Edition)** — `HBG2HealScan`, when `luciHealPermanent` (or a
  cheat bed) is active, does three things per scan:
  1. **Strong cure of serious lasting conditions** (`DriveDownSerious`): drains severity of everything in
     `HBG2Core.SeriousCurableDefs` at `factor × 6/day` (overpowers self-worsening like stroke's +2/day), then
     removes it. That set is built once at startup from **every `RecipeDef.removesHediff` (bad, non-added-part)**
     → Fracture, HemorrhagicStroke, SpinalCordParalysis, LungCollapse, vanilla HearingLoss… plus More Injuries'
     **brain-damage symptoms** (matched by their shared `BrainDamageTreatmentProps_ModExtension`, resolved by
     name) plus curated extras (vanilla `HeartAttack`). Auto-adapts to other injury mods.
  2. **Cheat bed only** (`HandleCheatExtras`): restores the vital organ parts (Heart/Lung/Kidney/Liver — skips
     bionic'd parts) so MIFB organ-failure + heart-arrest locks self-clear, force-removes the cardiac/clinical-
     death lock hediffs (`CheatRemoveDefNames`, now incl. vanilla `HeartAttack`), and regrows the biggest limb.
  3. **Slow LHM-style picker** (`TryHealOnePermanent`): one random permanent injury / scar / chronic disease on
     a `10000 / WoundFactor`-tick cadence (→ 3/9/15× Luciferium), the cosmetic Luciferium flavour. Excludes the
     serious set (handled by 1) and **never strips LHM's regrowing-limb hediff** (`HBG2Core.IsRegrowing`).
  Acute non-surgical emergencies (active `CardiacArrest`, organ failure, clinical death) are **not** auto-cured
  on the normal Luci-edition beds — only the cheat bed (via organ restore + lock clear) or normal treatment.
- **Parasites, illnesses, modded conditions (2.1)** — `HBG2HealScan.HandleConditions` asks the framework's `KitHealth` classifier what a
  hediff is and whether it may be cured passively (never anesthesia, addictions, implants, pregnancy, life support, hidden or undiagnosed
  conditions). `hbg2.cureParasites` (on): a `Parasite` (gut worms, muscle parasites, modded ones) is removed with a stateless chance per scan
  (`KitHealth.Chance`, mean ~8 h / wound factor), no Luciferium edition needed. `hbg2.cureDiseases` (on, but only with the Luciferium edition
  or in the cheat bed): `Disease`, `Acute` and `Temporary` conditions lose severity at `factor x 6/day` and are cured at the floor;
  `hbg2.cureModded` (on) adds modded ones (`KitHealMask.Modded`). Cures go through `KitHealth.Cure`, never a raw `RemoveHediff`. A tier that is
  switched off cures nothing. The old More-Injuries-only block list is replaced by the classifier's `Excluded`/`None`.
- **Heal messages (2.1.1)** — setting `HBG2Settings.HealMessages` (Never / one summary per colonist and hour (default) / one per scar); `HBG2HealMessages` collects scar cures and sends the summary ("Healed on Bob: cut x7, bite x3").
- **Double/royal "effect for both"** — automatic: all levers are per-occupant (per-pawn Heal, per-pawn
  immunity stat, per-pawn scan). Only `size (2,2)` is needed.
- **Royal-bed recognition** — vanilla Royalty AND VFE Empire recognise a royal bed ONLY by exact ThingDef
  defName in `RoyalTitleDef.bedroomRequirements` → `RoomRequirement_ThingAnyOf.things` (no tag/flag). So
  `Patches/RoyalBedRecognition.xml` appends `HBG2_Bed{Herbal,Robotic,Cyber}Royal` + `HBG2_CheatBedDouble` to
  every bedroom bed list (one `PatchOperationAdd`, `MayRequire` Royalty, covers VFEE titles too since they're
  `RoyalTitleDef`). The royal variants also default `bed_defaultMedical=false` so a noble can actually OWN them
  (a medical bed calls `RemoveAllOwners`); the medical toggle never affected recognition, only ownership.

## Cheats (mod settings)

Settings run on JB Framework (`HBG2Settings.Register`): sections Healing, Beds, Cheats (hidden until
`hbg2.showCheats`). Cheats: cost → vanilla bed cost (by form) **or** → 1 resource; construction skill → 1; the Archotech
miracle bed. `DefMutator` writes every def change through `KitDefEdits` (groups healing/beds/cheats/groups/research) and
restores exactly on toggle-off.

## Saves and removal

- A save names no class of this mod. Per-save state (the first-bed letter flag) is the framework's `SaveData`; the heal scan keeps only
  transient countdowns, forgotten through the framework's `MapData` reset. The 1.x `HBG2_HealMapComponent` (no fields; one per map in
  1.x saves) is a `LegacyComponent`: an empty class, read from old saves, never written again.
- What a save does hold: Gen 2 beds (things of this mod's defs). "Prepare for removal" (Beds section, Mod settings > Hospital Beds Gen 2 >
  Diagnosis) removes every one of them (placed ones drop their materials like a deconstruction, minified ones, blueprints, frames,
  packed beds in inventories and caravans) and switches the Beds section off (settings are global: switch it back on if you keep the mod). After that and a save, the mod can be removed without an error of ours.
- Removed without preparing: vanilla logs red load errors for every missing bed (about six lines per bed: missing def, then the failed
  registration of the bed; a packed bed in an inventory adds two while playing) and drops the beds; colonists sleep elsewhere, the colony
  plays on. Measured 25.11.2026 with 14 placed + 2 packed beds: 96 vanilla red lines, 0 naming this mod or the framework, 3 colonists
  before and after one day. Nothing of ours runs then, so this is the floor vanilla allows.
- Tests: `jbmod HospitalBedsGen2 saveload hbg2_sl --build hbg2.saveprep --load hbg2.savecheck`, then `removal hbg2_sl` (unprepared) and
  `removal hbg2_prepared --build hbg2.saveprep,hbg2.prepremoval` (prepared). Old saves: suite `hbg2.oldsave` loaded on a save of an older
  build.

## Build

`JBFramework/tools/jbmod HospitalBedsGen2 build` (1.7, then 1.6 compile-only; `Source/HospitalBedsGen2.csproj` imports
`JBFramework/build/JBMod.props`; `<JBGuard>true</JBGuard>` makes the same build write `Guard/<version>/Assemblies/HospitalBedsGen2.Guard.dll`
and `Guard/Languages`: commit the whole `Guard` folder). With the framework 1.6 loads `Common` + `1.6`, without it `Guard` + `Guard/1.6` (the frozen 1.x state of 24.11.2026 lives in git, commit a13b7db). In-game suites: `jbmod HospitalBedsGen2 test all` (suites `hbg2.*`
in `Source/Tests`, compiled only with JB_TESTS); without the framework: `jbmod HospitalBedsGen2 noframework` (`JB_UI_SHOTS=1`, `GAME_LANG=German`). German settings texts: `python3 -I Source/tools/german_settings.py` after
`jbmod HospitalBedsGen2 lang --refresh`. Ships no `0Harmony.dll` and no `JBFramework.dll`.

## Textures

Custom top-down bed sprites in `Textures/Things/HBG2/Beds/<defName>_{south,east,north}.png`, referenced per def via
`texPath Things/HBG2/Beds/<defName>`, `Graphic_Multi` + **`Cutout`** shader (the sprites are full-colour with a
transparent background — no `colorTwo`/mask tinting). Each tier reads at a glance: herbal = green cross/herbs,
robotic = blue vitals screen + treatment arm, cyber = teal mechanite core; royals add ornate gold trim; the cheat
beds are glowing gold archotech. `drawSize`: singles/cheat-single `(1.5,2)` (1×2, 192×256 = 3:4 aspect),
doubles/royals/cheat-double `(2.05,2.05)` (2×2, 256×256). Animal beds use `Graphic_Single`.

Pipeline: south frames generated by Codex's built-in `image_gen` ("Image 2") from the Fast Regen look as a style
reference; **east = south rotated 90° CCW, north = 180°** (System.Drawing `Rotate270FlipNone` / `Rotate180FlipNone`),
matching Fast Regen's proven per-direction convention (head/pillow: south=top, east=left, north=bottom; west is
auto-mirrored from east by `Graphic_Multi`). Originals + the generator prompts live in repo `hbg2-tex/`.

<!-- github-only:start · shown on GitHub only; the release tools strip this block from the Workshop package -->
## Support

[![Like the mods? Feed the modder.](https://mods.jberger.de/kofi.png)](https://ko-fi.com/jbmods)

The mods are free and stay free. The tip jar is optional: [ko-fi.com/jbmods](https://ko-fi.com/jbmods). Missing a feature or a whole mod? [Commissions are open](https://ko-fi.com/jbmods/commissions), and whatever gets built is released for everyone.
<!-- github-only:end -->
