"""Writes Core/GameLines.txt from the RePoE export of Path of Exile 2 (MIT, https://github.com/repoe-fork/poe2).

Run it after a game patch, with the files of BuildModTiers.py and four more:
    curl --compressed -o skill_gems.json https://repoe-fork.github.io/poe2/skill_gems.min.json
    curl --compressed -o skills.json https://repoe-fork.github.io/poe2/skills.min.json
    curl --compressed -o augments.json https://repoe-fork.github.io/poe2/augments.min.json
    curl --compressed -o tree.json https://repoe-fork.github.io/poe2/passive_skill_trees/Default.min.json
    python -I scripts/BuildGameLines.py mods.json skill_gems.json skills.json license.txt 1.0.1 augments.json tree.json

First the skill gems, "name|kinds|weapons|gives|uses". Weapons are the ones the skill works with, empty when it does not care. Gives and uses
are what a skill builds up and what it spends or needs, such as Power Charges. After a line with "=" every modifier line that equipment can
have, runes included, with # for each number. After another "=" the notable passives an amulet can allocate, "name|what it changes". Only the
Attributes, Resistances and defences of the character are named there, most passives change none of them.
"""
import json, os, re, sys

KINDS = ("attack spell minion projectile melee slam totem companion warcry herald banner curse mark remnant shapeshift invocation "
         "grenade trap fire cold lightning chaos physical").split()
WEAPONS = {"Bow": "Bow", "Crossbow": "Crossbow", "Warstaff": "Quarterstaff", "Spear": "Spear", "Dagger": "Dagger", "Claw": "Claw", "Flail": "Flail", "Wand": "Wand", "Staff": "Staff",
           "Talisman": "Talisman", "TrapTool": "Trap", "One Hand Mace": "Mace", "Two Hand Mace": "Great mace", "One Hand Sword": "Sword", "Two Hand Sword": "Great sword",
           "One Hand Axe": "Axe", "Two Hand Axe": "Great axe", "CrestShield": "Shield", "Targe": "Shield", "TowerShield": "Shield", "Buckler": "Buckler", "Unarmed": "Unarmed"}
CHARGES = ("Power", "Frenzy", "Endurance")

mods, gems, details = (json.load(open(p, encoding="utf-8")) for p in sys.argv[1:4])
clean = lambda text: re.sub(r"\[([^\]|]*\|)?([^\]]*)\]", r"\2", text)
shape = lambda text: re.sub(r"\(-?[\d.]+-+[\d.]+\)|\d+(?:\.\d+)?", "#", text).strip()

lines = set()
for mod in mods.values():
    if mod["domain"] in ("item", "desecrated", "crafted") and mod["generation_type"] in ("prefix", "suffix", "unique", "corrupted"):
        lines.update(shape(l) for l in clean(mod.get("text") or "").split("\n") if re.search("[A-Za-z]{3}", l))

for augment in json.load(open(sys.argv[6], encoding="utf-8")).values():
    for part in augment["categories"].values():
        for text in (part.get("stat_text") or []) + (part.get("bonded_stat_text") or []):
            lines.update(shape(l) for l in clean(text).split("\n") if re.search("[A-Za-z]{3}", l))

# The passives come with the names of their stats, not with a text. A stat of someone else, a limit or a scaling changes no total.
AWAY = re.compile(r"^(?:minion|companion|totem|enem|allies|base_penetrate|penetrate|base_reduce_enemy|reduce_enemy|treat_enemy|hits_ignore|damage_(?!taken)|spell_damage|"
                  r"base_attack_damage|exposure|ignites_apply|freeze_applies|chaos_damage_over|base_banner)|maximum_\w*resist|threshold")
CHANGES = ((r"strength|attributes", "Strength"), (r"dexterity|attributes", "Dexterity"), (r"intelligence|attributes", "Intelligence"),
           (r"fire_\w*resist|(?:elemental|all_elements)\w*resist|resist_all_elements", "Fire Resistance"), (r"cold_\w*resist|elemental\w*resist|resist_all_elements", "Cold Resistance"),
           (r"lightning_\w*resist|elemental\w*resist|resist_all_elements", "Lightning Resistance"), (r"chaos_\w*resist", "Chaos Resistance"),
           (r"^(?:base_)?maximum_life|^life_\+%|^X_life$", "Life"), (r"maximum_energy_shield|^energy_shield_(?:\+|from)|armour_evasion_energy_shield", "Energy Shield"),
           (r"^(?:base_)?evasion\w*_\+|evasion_rating_\+%$|armour_(?:and_)?evasion|evasion_and_physical", "Evasion"),
           (r"^(?:base_|body_)?(?:physical_damage_reduction_rating|armour)_\+|armour_(?:and_)?evasion|evasion_and_physical", "Armour"),
           (r"damage_taken\w*_\+%", "damage taken"))
passives = {}
tree = json.load(open(sys.argv[7], encoding="utf-8"))["passives"]
for node in tree.values() if isinstance(tree, dict) else tree:
    if node["is_notable"] and node["name"] and not node.get("ascendancy"):
        said = passives.setdefault(clean(node["name"]), set())
        for stat in node["stats"]:
            # What stands behind "per" is only read, not changed.
            changed = re.split(r"_per_|_equal_to_", stat)[0]
            if not AWAY.search(stat):
                said.update(word for pattern, word in CHANGES if re.search(pattern, changed))

def texts(node):
    """Every sentence the game shows about a skill."""
    if isinstance(node, dict):
        for key, value in node.items():
            if key == "stat_text" and isinstance(value, dict):
                for text in value.values():
                    if isinstance(text, str):
                        yield from re.split(r"(?<=\.)\s+|\n", shape(clean(text)))
            else:
                yield from texts(value)
    elif isinstance(node, list):
        for value in node:
            yield from texts(value)

def resources(said, types):
    gives, uses = set(), set()
    for text in said:
        if "DNT" in text or re.search(r"\bcannot (?:gain|generate|apply)\b", text, re.I):
            continue
        for name in CHARGES:
            # The verb and the charge belong together, "Consume all Rage to gain Frenzy Charges" gives them and spends none.
            near = r"\b(?:(?!consum|spend|expend|per |gain|grant|generat).){0,45}?\b(?:%s)(?: and/or \w+)? Charges?\b" % name
            if re.search(r"\b(?:gain|gains|gaining|grants?|granting|generates?)" + near, text, re.I) and not re.search(r"\bwhen you generate|^Generate a .+ with\b|\bwhen you gain\b", text, re.I):
                gives.add(name.lower())
            if re.search(r"\b(?:consum\w*|spends?|spending|expend\w*|while you have|maximum)" + near + r"|\b" + name + r"(?: and/or \w+)? Charges? (?:was )?Consumed|\bper " + name + " Charge", text, re.I):
                uses.add(name.lower())
        if re.search(r"\b(?:gain|gains|gaining|grants?|granting|generating|regenerates?)\b (?:you )?(?:# )?Rage\b(?! regen)", text, re.I) and "Reavers" not in text:
            gives.add("rage")
        if re.search(r"\b(?:spend\w*|consum\w*|lose|offer)\b.{0,20}\bRage\b|\bper (?:# )?(?:Current )?Rage\b|\bstrengthens your Rage\b|\bRage cost\b|\bless Rage\b", text, re.I) and "Reavers" not in text:
            uses.add("rage")
        if re.search(r"\bchance to Poison\b|\bPoison(?:s|ing)? (?:enemies|targets|nearby)|\binflict\w*(?: \w+)? Poison\b|\bAlways Poison|\bapply\w* Poison\b", text, re.I):
            gives.add("poison")
        if re.search(r"\binflict\w*(?: \w+)? Bleeding\b|\bcaus\w+ Bleeding\b|\bBleeds? enemies", text, re.I):
            gives.add("bleeding")
        if re.search(r"\bLeech(?:es)? #|\bLeeched\b|\bLeech(?:es)? (?:Life|Mana)\b", text, re.I):
            gives.add("leech")
        if re.search(r"\b(?:gain|grants?|generat\w+|build)\b.{0,25}\bCombo\b", text, re.I):
            gives.add("combo")
        if re.search(r"\b(?:expend\w*|spend\w*|consum\w*|maximum|per)\b.{0,12}\bCombo\b", text, re.I):
            uses.add("combo")
    for kind, name in (("SkillConsumesPowerChargesOnUse", "power"), ("SkillConsumesFrenzyChargesOnUse", "frenzy"), ("SkillConsumesEnduranceChargesOnUse", "endurance"), ("ConsumesRage", "rage"),
                       ("ConsumesInfusion", "infusion"), ("SkillConsumesFreeze", "freeze"), ("SkillConsumesShock", "shock"), ("SkillConsumesIgnite", "ignite"), ("SkillConsumesBleeding", "bleeding"),
                       ("SkillConsumesParried", "parry")):
        if kind in types:
            uses.add(name)
    for kind, name in (("GeneratesInfusion", "infusion"), ("AppliesParried", "parry"), ("ActiveBlock", "block"), ("Hazard", "hazard"), ("ComboStacking", "combo")):
        if kind in types:
            gives.add(name)
    return gives, uses

skills = {}
for gem in gems.values():
    base = gem["base_item"]
    if base["release_state"] != "released" or not base["display_name"] or "|" in base["display_name"]:
        continue
    kinds, weapons, gives, uses = skills.setdefault(base["display_name"], (set(), set(), set(), set()))
    kinds.update(t for t in gem.get("tags") or [] if t in KINDS)
    parts = [details[i] for i in gem.get("grants_skills") or [] if i in details]
    active = [p["active_skill"] for p in parts if p.get("active_skill")]
    said = {s for p in parts for s in texts(p.get("stat_sets"))} | {s for a in active for s in re.split(r"(?<=\.)\s+|\n", shape(clean(a.get("description") or "")))}
    more, spent = resources(said, {t for a in active for t in a.get("types") or []})
    gives |= more
    uses |= spent
    if gem.get("gem_type") != "support" and active:
        # What the skill itself asks for. Parts that work with anything say nothing about the first one.
        weapons.update(WEAPONS[w] for w in active[0].get("weapon_restrictions") or [] if w in WEAPONS)

out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Core", "GameLines.txt")
with open(out, "w", encoding="utf-8", newline="\n") as f:
    f.write(f"# Path of Exile 2 {sys.argv[5]}. Generated by scripts/BuildGameLines.py from RePoE (MIT). Do not edit.\n")
    f.writelines(("# " + l.strip()).rstrip() + "\n" for l in open(sys.argv[4], encoding="utf-8") if l.strip())
    for name in sorted(skills):
        kinds, *rest = skills[name]
        f.write("|".join([name, ",".join(k for k in KINDS if k in kinds), *(",".join(sorted(x)) for x in rest)]).rstrip("|") + ("|" if not kinds and not any(rest) else "") + "\n")
    f.write("=\n")
    f.writelines(l + "\n" for l in sorted(lines))
    f.write("=\n")
    f.writelines((name + "|" + ", ".join(word for _, word in CHANGES if word in passives[name])).rstrip("|") + "\n" for name in sorted(passives))
print(len(skills), "skills,", len(lines), "lines,", len(passives), "passives")
