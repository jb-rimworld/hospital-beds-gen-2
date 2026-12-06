#!/usr/bin/env python3
"""Writes Common/Languages/German/Keyed/HBG2_Settings.xml: German for every key of the generated English HBG2_Settings.xml.
Run after `jbmod HospitalBedsGen2 lang` regenerated the English file. Fails when an English key has no German text here."""
import os, sys, xml.etree.ElementTree as ET
from xml.sax.saxutils import escape
MOD = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
EN = os.path.join(MOD, "Common/Languages/English/Keyed/HBG2_Settings.xml")
DE = os.path.join(MOD, "Common/Languages/German/Keyed/HBG2_Settings.xml")

G = {
 "HBG2.Section.healing": "Heilung",
 "HBG2.Section.healing.Desc": "Gen-2-Betten heilen Wunden, Infektionen und Krankheiten schneller und können alte Narben heilen. Aus: Gen-2-Betten heilen wie ein normales Krankenbett.",
 "HBG2.Section.beds": "Betten",
 "HBG2.Section.beds.Desc": "Die Betten im Baumenü, wie neue Betten starten, Farben, die Anzeige im Infofeld und der Brief zum ersten Bett. Aus: Es lassen sich keine neuen Gen-2-Betten platzieren; gebaute heilen weiter.",
 "HBG2.Section.cheats": "Cheats",
 "HBG2.Section.cheats.Desc": "Billigeres oder leichteres Bauen und das Archotech-Wunderbett. Aus: Die Cheats enden; schon gebaute Wunderbetten wirken weiter, außer abgeschaltete Bereiche hören ganz auf.",
 "HBG2.Section.cheats.Requires": "Ausgeblendet. Unter Allgemein „Cheat-Optionen zeigen“ ankreuzen.",
 "HBG2.SettingCat.Options": "Optionen",
 "HBG2.Setting.hbg2.showCheats": "Cheat-Optionen zeigen",
 "HBG2.Setting.hbg2.showCheats.Desc": "Zeigt den Bereich Cheats mit billigerem Bauen, Bauskill 1 und dem Archotech-Wunderbett.",
 "HBG2.SettingCat.Research": "Forschung",
 "HBG2.Setting.hbg2.researchMode": "Forschungsmodus",
 "HBG2.Setting.hbg2.researchMode.Desc": "Technologiestufe (Standard): Nichts aus dieser Mod braucht Forschung; alles, was zur Technologiestufe deiner Kolonie passt, ist sofort baubar. Was darüber liegt (z. B. Industrielles bei einem Stamm), braucht weiter das echte Projekt, bis ihr aufsteigt. Forschung: Die Vanilla-Forschungsprojekte sind nötig, genau wie früher. Unabhängig von Voreinstellungen und Schwierigkeit.",
 "HBG2.Enum.KitResearchMode.TechLevel": "Technologiestufe",
 "HBG2.Enum.KitResearchMode.Research": "Forschung",
 "HBG2.Setting.hbg2.offStopsWorking": "Abgeschaltete Bereiche hören ganz auf",
 "HBG2.Setting.hbg2.offStopsWorking.Desc": "Aus: Ein abgeschalteter Bereich fügt nichts Neues hinzu, gebaute Betten behalten aber Farben, Anzeige und Wunderkräfte. An: Auch das endet.",
 "HBG2.SettingCat.Scarsandpermanentinjuries": "Narben und bleibende Verletzungen",
 "HBG2.Setting.hbg2.healPermanent": "Alte Narben und bleibende Verletzungen heilen",
 "HBG2.Setting.hbg2.healPermanent.Desc": "Solange ein Kolonist in einem Gen-2-Bett ruht, heilen Narben, bleibende Schäden und chronische Krankheiten langsam, und anhaltende Leiden wie Brüche oder Schlaganfälle werden zurückgedrängt.",
 "HBG2.Setting.hbg2.cooperateLuci": "Narben dem Luciferium überlassen",
 "HBG2.Setting.hbg2.cooperateLuci.Desc": "Steht der Kolonist schon unter Luciferium (oder heilen ihn Luci Heals More / Luciferium Overhaul), überlässt das Bett Narben und chronische Krankheiten der Droge, damit nichts doppelt heilt.",
 "HBG2.SettingCat.Illnessesandemergencies": "Krankheiten und Notfälle",
 "HBG2.Setting.hbg2.cureParasites": "Darmwürmer und Muskelparasiten heilen",
 "HBG2.Setting.hbg2.cureParasites.Desc": "Gen-2-Betten beseitigen Parasiten (Darmwürmer, Muskelparasiten und modifizierte dieser Art), die sonst nur Behandlung loswird: Jeder Durchgang hat eine Chance, schneller mit dem Wundfaktor des Bettes. Braucht keine Luciferium-Ausgabe.",
 "HBG2.Setting.hbg2.cureDiseases": "Krankheiten und Notfälle sofort heilen",
 "HBG2.Setting.hbg2.cureDiseases.Desc": "Nur bei eingeschaltetem „Alte Narben und bleibende Verletzungen heilen“ und immer im Wunderbett: Grippe, Pest, Malaria, Mechanite, Herzinfarkt, Blutverlust, Chemieschäden und Ähnliches werden zurückgedrängt und geheilt, egal woher. Narkose, Sucht, Implantate, Schwangerschaft und Lebenserhaltung bleiben unangetastet.",
 "HBG2.Setting.hbg2.cureModded": "Auch Leiden aus anderen Mods heilen",
 "HBG2.Setting.hbg2.cureModded.Desc": "Erweitert die Einstellung darüber auf Hediffs anderer Mods, die der gemeinsame Klassifizierer als Notfall oder von selbst abklingend erkennt (More Injuries und Ähnliches). Aus: nur Grundspiel und offizielle Erweiterungen.",
 "HBG2.Setting.hbg2.healMessages": "Heilmeldungen",
 "HBG2.Setting.hbg2.healMessages.Desc": "Wann das Bett geheilte Narben meldet: nie, als eine Sammelmeldung je Kolonist und Stunde, oder eine Meldung je Narbe.",
 "HBG2.Enum.HBG2HealMessageMode.Never": "Nie",
 "HBG2.Enum.HBG2HealMessageMode.OneHourApart": "Gesammelt, höchstens stündlich",
 "HBG2.Enum.HBG2HealMessageMode.Always": "Immer, je Narbe",
 "HBG2.SettingCat.Whatthebedspeedsup": "Was das Bett beschleunigt",
 "HBG2.Setting.hbg2.speedUpDrugRecovery": "Auch Drogen- und Vergiftungsgenesung beschleunigen",
 "HBG2.Setting.hbg2.speedUpDrugRecovery.Desc": "Beschleunigt auch die Genesung von Überdosis, Lebensmittelvergiftung, Hunger, Drogentoleranz und Sucht. Narkose, Laktation und Drogenrausch werden nie beschleunigt.",
 "HBG2.SettingCat.Buildmenu": "Baumenü",
 "HBG2.Setting.hbg2.buildMenuGroups": "Betten im Baumenü gruppieren",
 "HBG2.Setting.hbg2.buildMenuGroups.Desc": "Vier Knöpfe im Baumenü (Einzel, Doppel, Königlich, Tier) statt einem Knopf je Bett; Stufe und Material wählst du in den Menüs, die sich öffnen.",
 "HBG2.Setting.hbg2.hideVanillaHospitalBed": "Normales Krankenbett ausblenden",
 "HBG2.Setting.hbg2.hideVanillaHospitalBed.Desc": "Nimmt das Krankenbett des Grundspiels aus dem Baumenü, weil Gen-2-Betten es ersetzen; gebaute Betten bleiben, und das Forschungsprojekt bleibt, weil Vitalmonitore es brauchen.",
 "HBG2.SettingCat.Newbeds": "Neue Betten",
 "HBG2.Setting.hbg2.newBedsMedical": "Neue Einzel- und Doppelbetten starten als Stationsbetten",
 "HBG2.Setting.hbg2.newBedsMedical.Desc": "Neu gebaute Einzel- und Doppelbetten der Gen 2 sind medizinische Betten (nur Patienten, niemand besitzt sie); aus, starten sie als persönliche Betten. Vorhandene Betten ändern sich nie.",
 "HBG2.SettingCat.Lookandinformation": "Aussehen und Information",
 "HBG2.Setting.hbg2.colourByRole": "Betten nach Rolle färben",
 "HBG2.Setting.hbg2.colourByRole.Desc": "Färbt Gen-2-Matratzen wie normale Bettlaken: medizinisch blau, normal grün, Sklave gelb, Gefangener orange.",
 "HBG2.Setting.hbg2.inspectReadout": "Zeigen, was das Bett tut",
 "HBG2.Setting.hbg2.inspectReadout.Desc": "Zeigt im Infofeld die Heilfaktoren, die Bettart und wer gerade heilt, und fügt der Infokarte drei Zeilen hinzu.",
 "HBG2.Setting.hbg2.firstBedLetter": "Betten einmal erklären (Brief)",
 "HBG2.Setting.hbg2.firstBedLetter.Desc": "Schickt je Spiel einen Brief, wenn das erste Gen-2-Bett gebaut ist, und erklärt persönliche Betten und Stationsbetten.",
 "HBG2.SettingCat.Building": "Bauen",
 "HBG2.Setting.hbg2.costNormalBed": "Baukosten des passenden normalen Betts",
 "HBG2.Setting.hbg2.costNormalBed.Desc": "Jedes Gen-2-Bett kostet so viel wie das passende normale Bett: Einzel wie ein Bett, Doppel wie ein Doppelbett, Königlich wie ein königliches Bett, Tier wie ein Tierbett.",
 "HBG2.Setting.hbg2.costOneResource": "Baukosten von einer Einheit",
 "HBG2.Setting.hbg2.costOneResource.Desc": "Jedes Gen-2-Bett entsteht aus einer einzigen Einheit seines Materials; geht vor den Kosten des normalen Betts oben.",
 "HBG2.Setting.hbg2.skillToOne": "Bauskill 1",
 "HBG2.Setting.hbg2.skillToOne.Desc": "Jeder Kolonist kann jedes Gen-2-Bett bauen.",
 "HBG2.SettingCat.Archotechmiraclebed": "Archotech-Wunderbett",
 "HBG2.Setting.hbg2.cheatBed": "Archotech-Wunderbett",
 "HBG2.Setting.hbg2.cheatBed.Desc": "Fügt das Archotech-Wunderbett hinzu (einzeln und königlich doppelt): eine Einheit Material, keine Forschung, heilt alles, auch verlorene Gliedmaßen.",
 "HBG2.Preset.standard": "Standard",
 "HBG2.Preset.standard.Desc": "Die ausgelieferten Heilwerte jeder Stufe.",
 "HBG2.Preset.gentle": "Sanft",
 "HBG2.Preset.gentle.Desc": "Näher am Grundspiel: Gen-2-Betten helfen, eine schwere Wunde dauert aber immer noch Tage.",
 "HBG2.Preset.strong": "Stark",
 "HBG2.Preset.strong.Desc": "Schnelle Regeneration: Am nächsten Morgen steht der Kolonist wieder auf den Beinen.",
 "HBG2.Compat.Royalty.What": "Königliche Gen-2-Betten und das Wunder-Doppelbett zählen für Kolonisten mit Titel als königliche Betten.",
 "HBG2.Compat.Ideology.What": "Gen-2-Betten für Menschen verbinden sich mit einem Schlafbeschleuniger, wie das normale Krankenbett.",
 "HBG2.Compat.Biotech.What": "Geburten in einem Gen-2-Bett bekommen einen Bonus auf die Ritualqualität; Laktation wird nie beschleunigt.",
 "HBG2.Compat.RimWard.What": "Gen-2-Betten arbeiten als RimWard-Krankenbetten; mit Hearth & Harbor nennt der Brief zum ersten Bett den gemeinsamen Knopf „Nutzung“; Narkose hält genau so lange wie in einem normalen Bett.",
 "HBG2.Compat.LuciferiumOverhaul.What": "Das Heilen von Narben wartet, solange Luciferium den Kolonisten heilt (Heilung, „Narben dem Luciferium überlassen“); nachwachsende Gliedmaßen werden nie angerührt.",
 "HBG2.Compat.LuciHealsMore.What": "Das Heilen von Narben wartet, solange Luciferium den Kolonisten heilt (Heilung, „Narben dem Luciferium überlassen“); nachwachsende Gliedmaßen werden nie angerührt.",
 "HBG2.Compat.MoreInjuriesContinued.What": "Brüche, Gehirnerschütterungen und andere selbstheilende Leiden heilen schneller; Hirnschäden heilen mit der Narben-Einstellung.",
 "HBG2.Compat.MoreInjuriesOrganFailure.What": "Organversagen erholt sich schneller; das Wunderbett löst Herzstillstand-Sperren.",
 "HBG2.Compat.QualityFactors.What": "Die Bettqualität verstärkt die Heilfaktoren weiter.",
 "HBG2.Compat.VanillaFactionsExpandedEmpire.What": "Königliche Gen-2-Betten zählen auch für dessen Titel als königliche Betten.",
}
TIER = {"Herbal": ("Kräuter", "einem Kräuterbett"), "Robotic": ("Robotik", "einem Robotikbett"), "Cybernetic": ("Kybernetik", "einem Kybernetikbett"), "Archotech": ("Wunderbett", "einem Wunderbett")}
for t, (short, dat) in TIER.items():
    G["HBG2.Setting.hbg2.wound" + t] = "Wundheilung (" + short + ")"
    G["HBG2.Setting.hbg2.wound" + t + ".Desc"] = "Wie viel schneller Verletzungen in " + dat + " heilen, vor dem Qualitätsfaktor des Betts."
    G["HBG2.Setting.hbg2.infection" + t] = "Infektionsheilung (" + short + ")"
    G["HBG2.Setting.hbg2.infection" + t + ".Desc"] = "Wie viel schneller Wundinfektionen in " + dat + " abklingen, vor dem Qualitätsfaktor des Betts."
    G["HBG2.Setting.hbg2.immunity" + t] = "Krankheitsimmunität (" + short + ")"
    G["HBG2.Setting.hbg2.immunity" + t + ".Desc"] = "Faktor für die Immunitätsgewinnrate in " + dat + " gegen Krankheiten wie Pest, Grippe oder Malaria."
    G["HBG2.Setting.hbg2.surgery" + t] = "Operationserfolg (" + short + ")"
    G["HBG2.Setting.hbg2.surgery" + t + ".Desc"] = "Faktor für die Erfolgschance von Operationen in " + dat + "; das Spiel begrenzt die Endchance weiterhin."
    G["HBG2.Setting.hbg2.tend" + t] = "Behandlungsbonus (" + short + ")"
    G["HBG2.Setting.hbg2.tend" + t + ".Desc"] = "Wird zur Behandlungsqualität jeder Behandlung in " + dat + " addiert."
G["HBG2.SettingCat.Herbalbedstier1"] = "Kräuterbetten (Stufe 1)"
G["HBG2.SettingCat.Roboticbedstier2"] = "Robotikbetten (Stufe 2)"
G["HBG2.SettingCat.Cyberneticbedstier3"] = "Kybernetikbetten (Stufe 3)"

keys = [e.tag for e in ET.parse(EN).getroot()]
missing = [k for k in keys if k not in G]
if missing: print("no German for: " + ", ".join(missing)); sys.exit(1)
os.makedirs(os.path.dirname(DE), exist_ok=True)
with open(DE, "w", encoding="utf-8") as f:
    f.write('<?xml version="1.0" encoding="utf-8"?>\n<!-- German for the settings registrations (Source/tools/german_settings.py). -->\n<LanguageData>\n')
    for k in keys: f.write("  <%s>%s</%s>\n" % (k, escape(G[k]), k))
    f.write("</LanguageData>\n")
print("wrote %d German keys" % len(keys))
