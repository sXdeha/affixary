<p align="center"><img src="docs/images/banner.png" alt="Affixary" width="840"></p>

<h3 align="center">Copy an item in Path of Exile 2. Know in a second whether to wear it.</h3>

<p align="center">
  <a href="https://github.com/sXdeha/affixary/releases/latest"><b>Download for Windows</b></a> &nbsp;·&nbsp;
  <a href="#getting-started">Getting started</a> &nbsp;·&nbsp;
  <a href="#shortcuts">Shortcuts</a> &nbsp;·&nbsp;
  <a href="README.tr.md">Türkçe</a>
</p>

<p align="center">Free, for Windows 10 and 11. Works with the English game client.</p>

<p align="center"><img src="docs/images/verdict.png" alt="The card in the game, turning from Equip to Salvage to Upgradable" width="840"></p>

You pick up a rare, and now you are doing math. Is 34 Life worth losing the Cold Resistance? Are you still capped? Does your build even want this?

Press **Ctrl+C** on the item. Affixary compares it with what you are wearing, looks at your build, and puts the answer on screen without leaving the game.

The app does the stat math, an AI model makes the call. You use your own key for that, and Gemini has a free quota. You don't need a Path of Building setup.

## A straight answer

![The Home page with the verdict Equip inside a green glass orb, and the stats gained and lost on both sides](docs/images/home.png)

- **One word first.** *Equip*, or what to do with the item instead: *Salvage*, *Disenchant*, *Sell*, or *Upgradable* when it is worth a little currency.
- **Then the trade.** The stats that matter most, gained and lost, against the piece you have on. Press **F8** for the rest: resistances that drop below the cap, modifier tiers and how sure the model is.
- **It checks what you would break.** If a swap leaves a skill or an item without the attributes it needs, the card says how much is missing and when you can wear it.

## Two finds, one upgrade

![An Equip together card for a ring, with the boots that make up for the lost Fire Resistance. Opened, it shows the biggest hit you survive](docs/images/pair.png)

This ring costs 30% Fire Resistance. Boots copied a little earlier bring it back, so the card says to wear both. Opened, it also shows the biggest hit you live through before and after.

## Shopping at a vendor

![Vendor mode with three offers: one to buy and two to leave](docs/images/vendor.png)

Press **Ctrl+Shift+F7** in the game and copy what the vendor sells. Affixary compares the offers with your gear and with each other, and tells you which one is worth the gold. Press it again when you are done.

## It knows your build

![The Build check page with resistances, the next target and what is still missing](docs/images/build.png)

- **Your weakest slot.** See which piece to replace next and what to look for on it. One button copies a search you can paste into any vendor window.
- **Your guide.** Import one from Maxroll or Mobalytics, or paste a Path of Building 2 code. Items are judged against that plan, at the stage you have reached.
- **Your skills and Spirit.** Copy a skill gem and press **Ctrl+Shift+F9** to add it. Affixary then watches its requirements, and tells you how many buffs fit.
- **All your characters.** Each one keeps its own gear, level, goal and history.

## Getting started

You need Windows 10 or 11 (64-bit) and the free [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (choose **Desktop Runtime**, **x64**).

1. Download **AffixarySetup** from the [latest release](https://github.com/sXdeha/affixary/releases/latest) and run it.
2. Press **Set up free key** on the first screen. This connects Gemini Decision 2, the option we recommend: it answers fast and Google offers it with a free quota. [How to get the key](#free-verdicts-with-gemini).
3. In the game, hover each piece you are wearing and press **Ctrl+C**. Affixary now knows your gear.
4. Open **Build → Character** and enter your Resistances, Life and Energy Shield once. Without them Affixary cannot warn you about caps, work out the biggest hit or find pairs.
5. Copy anything you find. The verdict appears over the game.

Keep the game language on English, because Affixary reads the English item text. The app itself speaks English and Turkish.

> **Windows says "Windows protected your PC".** The installer is not code signed, so SmartScreen warns about it. If you downloaded it from this page, choose **More info → Run anyway**. Each release lists the SHA-256 of its files if you want to check them first.

### Free verdicts with Gemini

1. In the window that opens, press **Create API key**. Google AI Studio opens in your browser. Sign in with a Google account and create a key.
2. Paste the key into Affixary and press **List models**. **gemini-decision-2** is already selected.
3. Press **Use this model**. From now on every item you copy is judged automatically.

Google's terms are for professional use from age 18, and ask for a paid plan for apps used in the European Economic Area, the United Kingdom and Switzerland. [Read them here](https://aistudio.google.com/docs/terms).

<details>
<summary><b>What free means here</b></summary>

- Google sets the limits and can change them. When you reach one, Affixary tells you and you can continue later. Judging an item usually takes two questions, and a promising pair can take up to four more. See [Google's current limits](https://aistudio.google.com/docs/rate-limits).
- Keep billing off in that Google project. Once billing is on, Google can charge for use.
- On the free quota Google may use the item and build text you send to improve its products, and people may read it.

</details>

<details>
<summary><b>Other ways, with or without a key</b></summary>

- **ChatGPT or Claude with a key.** Choose one under **Settings → Item analysis**. These keys are billed by use.
- **No key at all.** Affixary prepares the question, you paste it into a chat you already use and copy the answer back.

</details>

## Shortcuts

| Key | What it does |
| --- | --- |
| `Ctrl+C` | Judge the item under the cursor, or record it if you are wearing it |
| `F8` | Open or close the details on the card |
| `Ctrl+Shift+F7` | Vendor mode on or off |
| `Ctrl+Shift+F8` | Judge the item on the clipboard |
| `Ctrl+Shift+F9` | Record the suggested item as equipped, or add the skill gem you just copied |
| `Ctrl+F` | Search the items in your history, in the Affixary window |

The keys that work in the game can be changed in **Settings → Shortcuts**.

## Updates

When a new version is out, an **Update** button appears at the top of the window. Press it once: Affixary downloads the update from this page, checks it, restarts, and your characters and settings are still there. You can turn the automatic check off under **Settings → System**.

## Privacy and fair play

- Affixary reads the text the game puts on your clipboard when you press Ctrl+C. It does not read game memory, press keys or act in the game for you.
- It reads your character name, level and area from the game's log file, `Client.txt`. You can turn this off under **Settings**.
- After you copy an item in your bag, it follows the mouse for up to 12 seconds to see whether you put the item on. You can turn this off as well. Neither the log nor the mouse movement is sent anywhere.
- Characters, gear and history stay in a folder on your computer. API keys are encrypted for your Windows account.
- To judge an item, the item, the relevant gear and your build goal go to the provider you chose. On free plans some providers may use what you send to improve their products.
- The update check asks GitHub for the newest version number. There is no telemetry and no Affixary account.

## Good to know

- The verdict is advice from a language model, checked against the stats Affixary can read. It can be wrong, especially about unusual Uniques. If one looks off, press **Wrong verdict?**. The note stays on your computer, and you can attach it to a bug report.
- "Equip together" looks at what you copied in the last 30 minutes, two items at a time. Affixary cannot see whether you have sold one of them.
- The biggest hit is an estimate from Life, Energy Shield and Resistances. It leaves out Armour, Evasion and Block.
- Affixary does not calculate your DPS. For a big purchase, check the item in [Path of Building 2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2).
- Affixary does not know trade prices. Look up anything rare before you salvage it.
- Affixary tells worn items from found ones by where the mouse is, on screens from 16:10 to 21:9. Anything other than 16:9 is new and has not been tried on a real ultrawide yet, so please report it if your gear is not recorded. On 32:9, copy each piece you wear and press **More → Item Inspector → Record as worn** in the Affixary window.

Found a bug or an item it misreads? [Open an issue](https://github.com/sXdeha/affixary/issues) and paste the item text.

## Building it yourself

With the .NET 10 SDK on Windows:

```powershell
dotnet run --project Tests -c Release
.\Build.ps1
```

`Build.ps1` runs the tests and puts the installer and the update package in `outputs`.

Modifier tiers come from [RePoE](https://github.com/repoe-fork/poe2), which is available under the MIT License. Typical enemy accuracy and damage by level come from [Path of Building for PoE 2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2), also under the MIT License.

---

Copyright © 2026 sXdeha. All rights reserved. Affixary isn't affiliated with or endorsed by Grinding Gear Games in any way.
