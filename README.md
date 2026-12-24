<h1 align="center">Affixary</h1>

<p align="center"><b>Copy an item in Path of Exile 2. Know in a second whether to wear it.</b></p>

<p align="center">
  <a href="https://github.com/sXdeha/affixary/releases/latest">Download for Windows</a> ·
  <a href="#getting-started">Getting started</a> ·
  <a href="README.tr.md">Türkçe</a>
</p>

![Affixary showing the verdict Equip inside a green glass orb, with the stats gained and lost on both sides](docs/images/home.png)

You pick up a rare, and now you are doing math. Is 34 life worth losing the cold resistance? Are you still capped? Does your build even want this?

Press **Ctrl+C** on the item. Affixary compares it with what you are wearing, looks at your build, and puts the answer on screen without leaving the game.

![In-game panels: one says Equip, one says Salvage](docs/images/panel.png)

## What it does

- **Gives a straight answer.** *Equip*, or what to do with the item instead: *Salvage*, *Disenchant* or *Sell*.
- **Shows the trade.** Every stat you gain and lose against the piece you have on, including resistances that would drop below the cap.
- **Says what it means for survival.** See the biggest hit you live through before and after the swap, estimated from your Life, Energy Shield and Resistances.
- **Thinks in pairs.** When an item costs you a Resistance or an attribute that another recent find makes up for, the card says "Equip together" and names it.
- **Reads modifier tiers.** Open the details to see which rolls are T1.
- **Spots items worth improving.** A find with good modifiers for your build and room for more is marked Upgradable, with the next step to take.
- **Knows your class and your Spirit.** It tells you how many more buffs fit, and which one you would lose.
- **Knows your character.** It remembers your gear, level, resistances and build goal, for as many characters as you like.
- **Follows your build guide.** Import a guide from Maxroll or Mobalytics, or paste a Path of Building 2 code, and items are judged against that plan, at the stage you have reached.
- **Points at your weakest slot.** The Build page tells you which piece to replace next and what to look for on it, and copies a search you can paste into any vendor window.
- **Compares vendor items.** Copy a few in a row and see which one is worth the gold.

![An Equip together card for a ring, with the boots that make up for the lost Fire Resistance, and the same card opened to show the biggest hit you survive](docs/images/pair.png)

Here the ring costs 30% Fire Resistance, and boots copied a little earlier bring it back. The opened card on the right shows what both swaps do to the hits you can take.

![The Build page suggesting the amulet as the next upgrade](docs/images/build.png)

## Three looks

The pictures above show **Obsidian**, the look a new installation starts with. Its sounds of iron, coins and glass are made by the app itself. **Settings → General → Theme** has two more: a plain **Black** for OLED screens, and **Aero** for anyone who misses the glossy late 2000s. The pages and buttons stay in the same place, and the card in the game changes with the look.

![The same verdict in the Black look and in the Aero look with blue sky, grass and bubbles](docs/images/looks.png)

## Getting started

You need Windows 10 or 11 (64-bit) and the free [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (choose **Desktop Runtime**, **x64**).

1. Download **AffixarySetup** from the [latest release](https://github.com/sXdeha/affixary/releases/latest) and run it.
2. Press **Set up free key** on the first screen. This connects Gemini Decision 2, the option we recommend: it answers fast and Google offers it with a free quota. See [Free verdicts with Gemini](#free-verdicts-with-gemini).
3. In the game, hover each piece you are wearing and press **Ctrl+C**. Affixary now knows your gear.
4. On the **Build** page, enter your Resistances, Life and Energy Shield once. Without them Affixary cannot warn you about caps, work out the biggest hit or find pairs.
5. Copy anything you find. The verdict appears over the game.

### Free verdicts with Gemini

1. In the window that opens, press **Create API key**. Google AI Studio opens in your browser. Sign in with a Google account and create a key.
2. Paste the key into Affixary and press **List models**. **gemini-decision-2** is already selected.
3. Press **Use this model**. From now on every item you copy is judged automatically.

What free means here:

- Google sets the limits and can change them. When you reach one, Affixary tells you and you can continue later. Judging an item usually takes two questions, and a promising pair can take up to four more. See [Google's current limits](https://aistudio.google.com/docs/rate-limits).
- Keep billing off in that Google project. Once billing is on, Google can charge for use.
- On the free quota Google may use the item and build text you send to improve its products, and people may read it.
- [Google's terms](https://aistudio.google.com/docs/terms) offer the API for professional use by people aged 18 or over. For apps used in the European Economic Area, the United Kingdom and Switzerland they require a paid plan.

### Other ways

- **ChatGPT or Claude with a key.** Choose one under **Settings → Item analysis**. These keys are billed by use.
- **No key at all.** Affixary prepares the question, you paste it into a chat you already use and copy the answer back.

Keep the game language on English, because Affixary reads the English item text.

> **Windows says "Windows protected your PC".** The installer is not code signed, so SmartScreen warns about it. If you downloaded it from this page, choose **More info → Run anyway**. Each release lists the SHA-256 of its files if you want to check them first.

## Updates

When a new version is out, an **Update** button appears at the top of the window. Press it once: Affixary downloads the update from this page, checks it, restarts, and your characters and settings are still there. You can turn the automatic check off under **Settings → General → System**.

## Shortcuts

| Key | What it does |
| --- | --- |
| `Ctrl+C` | Judge the item under the cursor, or record it if you are wearing it |
| `F8` | Show or hide all stat changes in the panel |
| `Ctrl+Shift+F8` | Judge the item on the clipboard |
| `Ctrl+Shift+F9` | Record the suggested item as equipped |
| `Ctrl+K` | Find any page or action, in the Affixary window |

The global ones can be changed in **Settings → Shortcuts**.

## Privacy and fair play

- Affixary reads the text the game puts on your clipboard when you press Ctrl+C. It does not read game memory, press keys or act in the game for you.
- Characters, gear and history stay in a folder on your computer. API keys are encrypted for your Windows account.
- To judge an item, the item, the relevant gear and your build goal go to the provider you chose. On free plans some providers may use what you send to improve their products.
- The update check asks GitHub for the newest version number. There is no telemetry and no Affixary account.

## Good to know

- The verdict is advice from a language model, checked against the stats Affixary can read. It can be wrong, especially about unusual Uniques.
- If a verdict looks wrong, choose **More → This verdict is wrong**. It is saved on your computer only, so you can look at it later or attach it to a bug report.
- "Equip together" looks at what you copied in the last 30 minutes, two items at a time. Affixary cannot see whether you have sold one of them.
- The biggest hit is an estimate and leaves out Armour, Evasion and Block.
- Affixary does not know trade prices. Look up anything rare before you salvage it.
- Automatic tracking of what you equip works best at 16:9.

Found a bug or an item it misreads? [Open an issue](https://github.com/sXdeha/affixary/issues) and paste the item text.

## Building it yourself

With the .NET 10 SDK on Windows:

```powershell
dotnet run --project Tests -c Release
.\Build.ps1
```

`Build.ps1` runs the tests and puts the installer and the update package in `outputs`.

Modifier tiers come from [RePoE](https://github.com/repoe-fork/poe2), which is available under the MIT License.

---

Copyright © 2026 sXdeha. All rights reserved. Affixary isn't affiliated with or endorsed by Grinding Gear Games in any way.
