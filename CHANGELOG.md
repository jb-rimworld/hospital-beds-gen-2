# Changelog

## 2.0.0 (2026-11-25)
- Needs JB Framework now, on RimWorld 1.7 and 1.6. If JB Framework is missing, the game offers to install it and restarts once; until then this mod stays switched off, so nothing of it breaks. RimWorld 1.6 gets the same 2.0 version. Built and tested on RimWorld 1.7. The 1.6 build is best effort and untested.
- New settings window with search: Overview with presets (Standard, Gentle, Strong) and switches for Healing and Beds, then one page each for Healing, Beds, Compatibility and Diagnosis. Your old settings are taken over on the first start (a backup of the old file is kept).
- Cheats stay hidden until you tick "Show cheat options" on the General page.
- The Compatibility page checks that Quality Factors is really loaded and that bed quality still scales the healing.
- Build menu: four buttons (Single, Double, Royal, Animal) instead of a dozen. Picking a bed from a button opens the material menu once, as with every other bed.
- New single and double beds start as ward beds; royal beds stay personal. If you had saved the old setting "Tier beds are ownable by default", it is kept: your new beds start personal as before (Beds page, "New single and double beds start as ward beds"). Beds you already built never change, and a moved or reinstalled bed now keeps its mode and its owners. The first Gen 2 bed of a game sends one letter that explains this; saves that already have Gen 2 beds never get it.
- The inspect pane and the info card show what a bed does: healing factors including bed quality, ward or personal, who is healing right now.
- Gen 2 beds now speed up only injuries and illness. Anaesthesia, lactation and drug highs are never sped up (surgery and RimWard keep their timing). Recovery from addiction, drug tolerance, overdose, food poisoning and starvation is no longer sped up by default; tick "Also speed up drug and poisoning recovery" on the Healing page to get the old behaviour back.
- Ideology: Gen 2 beds link to the sleep accelerator. Biotech: births in a Gen 2 bed get a ritual quality bonus (Herbal as much as the vanilla hospital bed, higher tiers more).
- The vanilla "Hospital bed" research says why it is still needed (vitals monitors) while the vanilla bed is hidden.
- Hiding and showing beds no longer rebuilds the build menu, so materials you picked on other buttons are kept.
- The Archotech miracle beds can never be sold by traders or appear as rewards.
- Safe to remove: saves no longer contain any code class of this mod (the healing scan now runs without a map component of its own; saves made with 1.x or earlier keep loading, nothing is lost). Before removing the mod, use "Prepare for removal" (Mod settings > Hospital Beds Gen 2 > Beds, or the Diagnosis page): every Gen 2 bed is taken out of the game (placed beds drop their materials like a deconstruction, minified, carried and planned ones go too) and the Beds section is switched off (settings apply to every game: switch it back on if you keep the mod); save, then remove the mod, and the save loads without a single error. Removed without preparing, the game shows red load errors for every missing bed (vanilla does that for any removed building, a few lines per bed) and drops the beds; colonists sleep elsewhere and the colony plays on.
- If the healing scan ever hits an error (for example from another mod), it is logged once and the game goes on; repeated errors pause Healing with a letter instead of spamming the log.
- Bed descriptions no longer state fixed numbers; the info card shows the real values from your settings.
