# Changelog

## 2.2.0 (2026-12-06)
- No research needed any more, by default. Every Gen 2 bed (Herbal, Robotic, Cybernetic, single, double, royal and animal) can be built as soon as it fits your colony's tech level: an industrial colony builds all of them from day one, independent of difficulty and presets. A tribe still needs the real project for what is above its level, until it researches up.
- New setting "Research" on the General page: set it to "Research" to get the vanilla projects back (Complex Furniture, Microelectronics, Fabrication), exactly as before 2.2.0. Switching is instant and safe in a running colony.
- Existing saves get the new default too: beds that were still locked in a running colony open up. Nothing built is lost or changed.
- Needs JB Framework 1.4 or later (Steam updates it with this mod).

## 2.1.1 (2026-11-30)
- Hospital Beds Gen 2 no longer floods the message line when a bed cures scars. New setting "Heal messages": Never, one summary per colonist and hour (default, e.g. "Healed on Bob: cut x7, bite x3"), or one message per scar like before.

## 2.1.0 (2026-11-29)
- Needs JB Framework 1.2 or later (Steam updates it with this mod). Beds now use its shared rules for what passive healing may cure, the same ones Luciferium Overhaul 2.1 uses, so bed and drug never disagree.
- Gen 2 beds cure gut worms, muscle parasites and modded parasites of that kind (new setting "Cure gut worms and muscle parasites", on by default). Vanilla only ends them with repeated tending; in a Gen 2 bed each scan has a chance, faster with the bed's wound factor, about eight hours on average at factor 1. Needs no Luciferium edition.
- With "Cure old scars and permanent injuries" on, and always in the Archotech miracle bed: flu, plague, malaria, mechanites, heart attacks, blood loss, chemical damage and similar conditions are driven down and cured, whatever the source (new setting "Cure illnesses and emergencies outright", on by default).
- Conditions from other mods (More Injuries and the like) that the shared rules recognise as emergencies or self-limiting are included (new setting "Also cure conditions from other mods", on by default). Off: only vanilla and official expansions.
- Never cured, in any bed: anesthesia, addictions and tolerances, implants and bionics, pregnancy, life support, hidden or undiagnosed conditions and conditions a mod marks as not passively curable. Everything that is not clearly a condition of a known kind is left alone.
- Cures use vanilla's own removal, so a cataract goes from both eyes at once. A tier that is switched off heals like a vanilla bed and cures no parasites.
- New settings group "Illnesses and emergencies" on the Healing page.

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
