# Test corpus sources

Each `.txt` file holds one item text as the game copies it. `expected.txt` holds the exact expected reading of every item. Lines marked `unread` are modifiers the app does not understand yet.

## own-*

Items from old development copies of the project. They were cleaned: no character name, note, price or trade line. Names of rare items were replaced with neutral ones. Rolls and modifier lines are unchanged.

## ee2-*

From the parser tests of [Exiled Exchange 2](https://github.com/Kvan7/Exiled-Exchange-2), `renderer/specs/Parser/items.ts`. MIT License, Copyright (c) 2020 Alexander Drozdov. Trade notes and flavour text were removed.

## uniques.data

Every unique item as a player would copy it, written by `scripts/BuildUniques.py` from the data of [Path of Building for PoE 2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2). MIT License, Copyright (c) 2016 David Gowor. Item data (c) Grinding Gear Games. Rolls are the middle of their range.

## sidekick-*

From the PoE2 parser tests of [Sidekick](https://github.com/Sidekick-Poe/Sidekick), `WeaponParsing.cs`. Two gem texts in `Tests/CastingTests.cs` come from `GemParsing.cs` of the same project. MIT License, Copyright (c) 2020 Dominique Alexandre.

All of these projects use this permission notice:

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
