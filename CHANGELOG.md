# Changelog

## 1.15.0

**Better decisions**

- **Upgradable.** An item you should not wear yet, but that has at least two good modifiers for your build and room for more, now gets its own verdict with its own icon and sound. It names the next step, such as an Exalted Orb. Two strong modifiers alone no longer send you to the trade site.
- **Rings and dual weapons.** Affixary checks both slots. If the ring it wanted to replace carries attributes the rest of your gear needs, it tries the other ring and tells you why.
- **Spirit.** A large Spirit change is explained: how many more buffs fit, which of your copied gems would fit, or which active buff depends on it. The decision model is told the same.
- **Class.** Affixary knows which attributes, defences and weapons belong to each class. Your own plan still comes first.
- **Explanations** talk about the item in front of you instead of listing the same important modifiers every time.
- **Item rating.** 100 now means a very good item for that slot at your level. Modifiers Affixary could not count are named next to the number, and the details explain where the points come from.

**New tools**

- **Vendor search.** The Build check page copies a search for what you are missing, including weapon and spell damage. Paste it into a vendor's search box in the game and the matching items light up.
- **Resistances after the swap.** A verdict also shows where you end up, for example "Fire 31% → 49%". It only appears when Affixary knows both items and your character sheet.
- **Path of Building codes.** Paste a Path of Building 2 code as your build guide. It is read on your computer, and you check the result before it is saved.
- **Modifier tiers.** Open the details of an item to see the tier of each modifier, T1 being the best.

## 1.13.3

Checked against Path of Exile 2 1.0.1.

- **Traps**, **Tower Shields** and **Crest Shields** are now recognised. Before, Affixary refused to read them.
- **Runic Ward** is read and shown when you compare armour.
- Modifiers that give two attributes at once, such as "+14 to Strength and Dexterity", now count towards item requirements.

## 1.13.2

- Affixary also looks for a new version when you come back to its window, at most every half hour. Before, a copy left running could take six hours to notice one.

## 1.13.1

- New players are offered **Gemini Decision 2** first. It has a free quota, and the first screen now takes you straight to setting up the key.
- The key window explains what free use means, including Google's age and region rules.

## 1.13.0

The first public release.

- **Update** button: one press downloads the new version, checks it and restarts Affixary. Your data stays.
- Affixary now opens in English. Turkish is one click away on the first screen and in Settings.
- Setup offers to open the download page when the .NET Desktop Runtime is missing.
