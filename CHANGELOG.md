# Changelog

## 1.15.1

This version is about the decisions themselves. I ran tens of thousands of them with made-up characters and items, and these are the mistakes that turned up. A smaller set now runs before every release.

- **No pointless swaps.** An item that is not better in a single value is never recommended.
- **No missed upgrades.** An item you found that loses nothing and has more of something your build uses is now recommended, even when the model says no. Requirements are still checked, and items for sale stay with the model because they cost gold.
- **Staves, bows and other two-handed weapons.** Affixary now counts what you lose when your off-hand item comes off, including the attributes and Resistances the rest of your gear needs.
- **Every change is on the card.** Item rarity, regeneration, Block Chance and many other modifiers used to be left out. Gains and losses now get the same room.
- **Vendor offers with a price** skipped the Resistance check. They no longer do.
- **Resistances.** Giving up some of a high Resistance to fix your weakest one is no longer refused. A Resistance at the cap is still protected.
- **Spirit.** The card says how much Spirit is left, counts every tracked skill that reserves it, and tells you when one of them would turn off.
- A missing character level no longer turns a recommendation around, and an off-hand item is refused when your weapon needs both hands.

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
