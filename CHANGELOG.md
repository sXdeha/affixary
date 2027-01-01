# Changelog

## 1.23.10

Affixary opens in about half the time.

- **The window is there sooner.** On the PC it was measured on, it takes 0.3 seconds now. It used to be 0.7.
- **The card shows up faster after a copy,** and stutters less when the verdict comes in. You notice it most on the first item of a session.
- **Less work in the background** during the first seconds after the start.
- The download grew from 2.7 to 6 MB. That's the price for the faster start.

## 1.23.9

A smoother app, and verdicts that always say why.

- **Presses answer sooner.** Switches, pages, the gear bar and the mouse wheel start moving right after the press. You notice it most in a large window.
- **The first verdict of a session no longer stutters.** The card used to stand still for a moment before it showed its first answer. A slow disk doesn't hold it up either.
- **Every verdict says why.** When the numbers don't explain it, the card points to the line on the item that matters most. An offer above your level tells you which level it needs.
- **All Resistance gaps are told at once.** A swap that opened two or three gaps used to name only one of them.
- **A second copy of a Unique you already wear** is turned down when none of its rolls is higher.
- **More items are read.** Weapons with four-digit damage used to be refused. Charm Slots on belts are compared now, all rune lines are known, and modifier tiers match patch 1.0.1.2.3.
- **Your Resistances after the swap show up more often.** Most anointed amulets, bonded rune lines and Hinekora's Lock no longer hide them.
- **Small things.** The welcome window shows its last line in full, and the panel settings fit the compact window.

## 1.23.8

A tidier app. Nothing about the verdicts changed.

- **The Build pages say things once.** Open resistances and weak items were listed again right next to the bars and slots that already show them.
- **Skills tell their level and the level they need apart.** It used to say "Level 17, Level 58". Now it says "Requires Level 58".
- **Your guide lists support gems by name,** and tells you which main skills you have not recorded yet.
- **Menus show what is chosen.** The current choice is gold and marked. The tray menu and the small hints by the pointer now look like the rest of the app.
- **You can see where the keyboard is.** Press Tab and the same gold line follows you over every button, row and choice.
- **The card shows that it is waiting.** Its gold mark glows slowly until the answer comes.
- **Pages fit better.** No settings page needs scrolling at the normal window size, and longer pages fade out at the bottom instead of cutting a line in half.
- **The weakest element is named only when that is true.** The open card could say "Still weakest: Fire" although Lightning had been weaker a moment before.
- **Small things.** Texts of different sizes share one line, button texts have room again, the forms line up, one item is no longer "1 items", and big numbers are written the same way everywhere.

## 1.23.7

- **Ultrawide and 16:10 screens.** The app now records the gear you wear on screens from 16:10 to 21:9. Before, it only did so at 16:9 and judged your own gear as if you had just found it.
- **The clipboard key gives a verdict.** With auto-send on, Ctrl+Shift+F8 and "Inspect clipboard" now judge the item. They used to read it and stop there.
- **The question about sending is clear.** For ChatGPT, Claude and other Gemini models it said "for this session", but the choice is kept after a restart until you turn it off. Now it says so.
- **A refused project is not called a wrong key.** If the provider turns down your project, the app points you to its access and billing.
- **Quivers and shields show the weapon you give up.** The lost Weapon DPS comes first on the card, and a quiver says that it needs a Bow in the other hand.
- **The first screen and the guide say what is read.** That is the items you copy and, unless you turn it off, the game's log file for your level.

## 1.23.6

Mostly fixes for things that went wrong when a save failed or something changed at the wrong moment. If your build guide names the same item in more than one stage, import it again.

- **Off stays off.** If you turned auto-send off while your profile could not be saved, it could be on again after a restart. Your choice is kept now.
- **Your answer counts for the item you were asked about.** Putting on or copying another item while "Delete record" or "Record as worn" was waiting for an answer could remove or record the wrong one.
- **Undo works for your other weapon set.** A weapon record removed from the set you are not using can be brought back, and it no longer blocks earlier changes.
- **Copying again really continues.** After a busy service, copying an item that was already waiting did nothing. Now everything that waits goes on.
- **Waiting items are not lost.** If their file is locked, the app no longer says they were cleared, and changing character keeps them.
- **What you type in the character form stays**, even when saving a copied item fails in the background.
- **Guides keep repeated names.** An item or heading that appears in several stages is no longer dropped, so the app knows when you need it.

## 1.23.5

A large round of fixes. If you use a bow, open your character once after updating and check that your Resistances and Attributes are filled in. Equipping a quiver used to clear them.

- **Quivers no longer wipe your character values.** The line "Can only be equipped if you are wielding a Bow." was taken for an unknown effect, so the app forgot your Resistances and Attributes and stopped warning you about losing them.
- **Better reading of item text.** Negative rolls, catalyst quality, "Unscalable Value" and the story text on Uniques now give the same result in the simple and the detailed copy.
- **Two-handed weapons show the whole loss.** The Resistance on the shield or focus that comes off is counted, even when your values are only an estimate.
- **No more second wand or sceptre.** The app could suggest a pair the game does not let you wear.
- **A lost connection never destroys an item.** An item the AI liked could still get "Disenchant" when a follow-up question failed. Now it is kept, and the card says why.
- **Fairer groups.** Only the item that causes a problem is turned down, not everything you copied with it. Two good offers for the same slot no longer cancel each other out without a reason.
- **What you type stays.** Copying an item in the game, switching tabs or minimising the window no longer clears a form you are filling in. A deleted gear record can be undone.
- **Safer saving.** If the app or the computer stops in the middle of a save, Affixary opens again. An update or installation that was cut short can be finished by running it again.
- **"DELETE DATA" deletes everything.** Your encrypted API key and a few records used to stay behind after uninstalling. Uninstalling also works with the default Windows script settings now.
- **Lighter while it thinks.** With the window open, waiting for an answer takes about half the processor time it did.

## 1.23.4

This update is about build guides. If you imported a long guide before, import it again. Only its first part was read back then.

- **What your guide requires is never sold.** A Unique the build cannot work without could still get "Sell" or "Disenchant" when the summary of the guide had put it in another list or added a word to its name. Now it is kept, and it stays on while you wear it.
- **Reading a guide works with Gemini Decision 2.** That model only picks between answers, so every attempt failed. Now gemini-3.5-flash-lite reads the guide, with the same key.
- **Long guides are read to the end.** The limit went from 16,000 to 60,000 characters. If something still does not fit, the app says so.
- **Lines like "Life < 1200" stay in.** Everything between "<" and ">" used to disappear from a copied guide.
- **Your corrections count everywhere.** When you change a goal in the form, the old sentence from the guide no longer lives on behind it.
- **All your targets reach the verdict.** Only the first four defence targets, stats to avoid and required Uniques were sent. Now all of them are.
- **Less guessing in the import window.** You can stop waiting without losing your text, a busy service or a used up quota is explained, and a note about a missing section stays until you fill the gap.

## 1.23.3

- **A stopped update no longer locks you out.** If the disk was full or the computer shut down just as an update began, Affixary could refuse to open and the update could not be repeated. Now the old version still opens, and running the update again works. If it stops later, while files are being replaced, the message says what to download and where.
- **A first start that was cut short recovers.** If the app closed while it saved your very first character, it would not open again. Now it picks that character up, or starts over if the file was not finished.
- **"Copy again" really works.** When the AI service was busy and more items were waiting, copying again did nothing. Now it goes on with all of them, and none is lost.
- **Changing the answer language while you wait** no longer leaves "Connecting" on the screen. The app tells you that the item is still in the queue.
- **Text fits at 125% display scale.** Windows drew some letter sizes one pixel too large on many laptops, so a few names did not fit their place.
- **Your price notes stay out of the "wrong verdict" record.** That file never leaves your computer, but the "Note:" line had no business in it. Older records are cleaned the next time you add one.

## 1.23.2

- **The number on the card is the number you need.** When it says "Equip it once your Strength is 140", then at 140 the item goes on and all your skills and gear keep working. It now counts the shield a two-handed weapon takes off, slots a Unique closes, and Uniques that change requirements.
- **Everything you are short of, at once.** Missing both Strength and Intelligence? The card names both right away, not one after the other.
- **Spare Spirit no longer costs you a good item.** If none of your recorded skills uses the Spirit you would lose, the AI is told so. In our tests it stopped turning down upgrades for that reason.
- **Buffs that can come back.** Take off an item with "You have no Spirit" and the card tells you which recorded buff fits again.
- **Melee weapon range is read.** The "Weapon Range" line no longer counts as an unknown effect, and a weapon with a different reach is never called better on numbers alone.

## 1.23.1

- **An old answer no longer beats a new one.** Record a new skill or new character values and the same two items are judged again. Verdicts that relied on your second weapon set are dropped when that set changes.
- **The Vertex works in both versions.** With "Equipment has no Attribute Requirements" your gear needs no attributes, and taking the helmet off names what would stop working.
- **Uniques your guide needs are safe.** The app will not tell you to sell one, and it warns you when another item would close its slot.
- **The Bringer of Rain costs Spirit too.** If your chest piece carried Spirit, the card says which buffs will not fit any more.
- **The real obstacle comes first.** You are not told to wait for Strength when the item would turn off your buffs anyway. If two pieces of gear would stop working, both are named.
- **An item you cannot wear no longer beats one you can.** With two finds for the same slot, or two offers at the vendor, the one that would switch off a skill stays out of the running.
- **No gold for gear you cannot equip.** If the game marks a requirement as unmet, the vendor verdict is "Do not buy", even before you enter your character's values.
- **Clearer numbers.** When a Unique closes a second slot, the card counts the Resistance of both items. When two pieces of gear lack an attribute, it says how much is missing.
- **Nothing recorded yet?** The card now also tells you what to do if the slot is simply empty.
- **Notes stay private.** The "Note:" line on an item, usually your price, is no longer sent to the AI.
- **Kalandra's Touch** no longer doubles a ring that forbids a second one.

## 1.23.0

- **It reads every Unique in the game.** All 470 of them and about 1,800 base types were run through the reader. Flails, bases without defences and dozens of lines it used to skip now count.
- **It understands Uniques that change the rules.** "Can't use Body Armour" means your chest piece comes off too, so its stats count as lost. "You have no Spirit" turns off your buffs, and the card names them. The same goes for lines that forbid a kind of skill or keep a Resistance at 0.
- **Stats that depend on your character become numbers.** "2% increased Spell Damage per 10 Intelligence" shows up as the bonus you would really get from your recorded totals.
- **It knows who a Unique is for.** If you leave one behind that another build would want, the card says so, for example "Fits Rage builds."
- **No weapon your skills cannot use.** If a recorded skill only works with a Quarterstaff, you are no longer told to equip a Bow.
- **Weapon DPS counts the penalty.** Quill Rain's "40% less Attack Damage" is now part of its DPS.
- **A calmer card.** Three equal attributes or Elemental Resistances are one line, long names are shorter, and nothing is said twice. "Other effects" stands once at the end, and the reason you cannot wear something is one short sentence.

## 1.22.1

- **"Do not equip yet" tells you what is missing.** An item that is better but cannot be worn today now says why, and what to do with it, for example "Needs 72 Dexterity, you have 58. Keep it until then." The reason used to be hidden behind another text.
- **It names every skill you would lose.** If a swap leaves you short of an attribute, the card lists each skill and item that would stop working, skills first, and how much you need from elsewhere. It used to stop at the first one it found.
- **It knows when you do not meet a requirement.** The game marks that in the text it copies, and Affixary now reads the mark. Attributes you gained since you last typed in your totals no longer hold an item back.
- **Armour, Evasion and Energy Shield are weighed by what they do.** The card shows how many hits you would evade and how much of a usual physical hit your Armour would absorb, before and after the swap. The model gets the same numbers, plus how much longer or shorter you would last against each damage type. These are estimates for a typical enemy at your level.

## 1.22.0

- **Every prefix and suffix counts.** All the regular ones are part of the comparison now, and so are many more implicit, corrupted and desecrated modifiers. Effects that are not a simple number show up on the card too, for example Culling Strike.
- **It checks what your skills can use.** Record your skills and Affixary points out modifiers none of them benefits from, such as grenade bonuses without a grenade skill. Those are no longer named first.
- **Fewer good items turned down.** Losing some Resistance, even below 75%, no longer means an automatic no when the same item gives back more defence than it takes.
- **Penalties count.** A line like "10% reduced Movement Speed" is now read as a loss.
- **Fairer verdicts on two-handed weapons.** Every item is judged from both sides. The second look left the shield or second weapon you would take off in place, which made two-handed weapons look better than they are.
- **Spirit your buffs need counts as needed.** An item that takes it away no longer gets credit for "unused" Spirit.
- **"See why" gives the reason.** It is asked for what decides the verdict, not for a second list of what the card already shows.
- **The longest stat names fit too.** A few rare ones, such as Skill Movement Penalty reduction, could still end in three dots on the card. They are now written shorter, and "Projectiles" is no longer shortened to "Proj.s".

## 1.21.3

- **Spirit warnings you can trust.** If you have more buff skills recorded than your Spirit can hold, the card no longer acts as if all of them were active.
- **No more white flash.** A white strip could show for a split second at the top of the card when the verdict arrived. It is gone.
- **Stat names in full.** Long names such as Base Critical Hit Chance no longer end in three dots on the card.
- **Two-handed weapons show both items you give up.** Compare one while you hold two weapons and the card names both.
- **"See why" sticks to what changes.** A Resistance or Attribute that is the same on both items is not called a loss anymore.

## 1.21.2

- **The card starts with what you would lose.** When it says no, the two losses that matter most for your character come first. They depend on your weapon and on where your Resistances stand.
- **Small lines stay small.** Shorter Ignite, flask bonuses and Light Radius no longer stand in front of Life or Evasion.
- **Armour and Evasion are read together.** If one simply replaces the other, it is not shown as a big win.
- **Shorter details.** The biggest hit you can survive is listed only where it changes, along with your weakest element.
- **"See why" gets to the point.** It explains the loss that decided the verdict and does not repeat itself.
## 1.21.1

- **Icons sit where they should.** The pin and the F8 key on the card are centered now, and so are the other icons that were slightly off.
- **The tabs stay put.** In Settings, Build and History the bar at the top no longer moves when you scroll the page.
- **No more cut text.** The level line under your character name stays whole while the window changes to compact and back.
- **No more flicker on the card.** "See why" used to jump to the top for a split second when the card opened. It now fades in at its own place.

## 1.21.0

**Finding your way**

- **Every page is one press away.** Build has its own bar with Overview, Skills, Guide, Build check and Character. History has All, Gear changes and This session. Before, half of these were hidden behind menus and small links.
- **Text you can read.** Faint lines are brighter, the small buttons have a frame, and no sentence is cut off anymore, in either language.
- **A calmer card.** In the game it now says one thing first: the verdict, why, and the stats that matter most. The other buttons show up when you point at it, and F8 opens the details.

**New keys**

- **Ctrl+Shift+F7 turns vendor mode on and off** while you play, with a short message that says which one it is.
- **Ctrl+Shift+F9 now also adds the skill gem you just copied** to your build. You no longer have to leave the game for it.

**Better verdicts**

- When a swap would leave you short of Strength, Dexterity or Intelligence, the card says how much you need and when you can wear the item, instead of just refusing it.
- The model is told what a change in Movement Speed means for you, so it is surer about boots.
- An item that is better in every stat is recognized more reliably, and an item that belongs in your other ring or weapon slot is sent there.
- Two swaps worn together are checked against your requirements more strictly.

**One look, in one piece**

- Obsidian is now the look of Affixary. The Black look is gone. If you liked its letters, choose **Modern** under Settings → General → Font.
- Whatever stays the same on a page stays still, lines that move glide to their new place, and only new things appear. Many of these changes used to jump.
- Resistances fill up in front of you, and the logo in the corner is the gold one from the orb.
- A new page for your session, with the number of items you checked in the orb.
- A page you have scrolled down stays where it is when something on it opens or changes.

**Fixed**

- A dark patch that came and went at the edge of the equipment bar when you moved the pointer over it.
- A second row of equipment pictures that could flash at the top of the page, mostly after moving the window to another monitor.
- The small black boxes behind the settings, sending and window buttons.
- The equipment bar stuttering and vanishing during a page change.
- The last English words on Turkish pages.

## 1.19.3

- **Fixed the nearly black picture while going full screen on HDR screens.** If HDR is on in Windows, the window went dark on the way and came back at the end. It now looks the same as on any other screen.
- Going full screen no longer leaves a cut-off piece of the smaller page at the left edge. It was easiest to see from the compact view.

## 1.19.2

- **Full screen is truly smooth now.** The graphics card moves the window, so it follows the full rate of your screen. It starts right away, nothing tears at the end, and a second click on the way turns it around. The compact view uses the same movement.
- Fixed the vertical stripes that showed up under the buttons when the window was pulled lower than its page. 1.19.1 brought them in.
- The orb grows and shrinks with the window while you pull, instead of changing its size after you let go.

## 1.19.1

- Fixed the white strip at the bottom of the window right after starting.
- Dragging the window around is smooth again. It was redrawing the whole page on every step.
- Pulling the window wider or narrower keeps every icon and letter in shape. The menu, the page and the equipment bar stay in their places while you pull, not only after you let go.
- The full screen button grows and shrinks the window in one clean movement. Text no longer shows double on the way, and there is no gap at the bottom on the way back.

## 1.19.0

- **The window has no title bar anymore.** The app fills it to the top edge and has its own buttons in the corner: forged metal in Obsidian, thin lines in Black. They move when you point at them. Dragging by the menu, snapping and double-click work as before.
- **Everything grows with the window.** Text, buttons, the orb and the equipment bar follow the size you give the window, not only in full screen.
- Pulling the window at its edge no longer leaves half-drawn pieces on the page. What you are typing stays where it is.
- The accent color in Obsidian now reaches everything: frames, lines, gems, the ring of the orb, buttons and glow. Green and red still mean good and bad, and item names keep their rarity color.
- New setting: **Font**, right under Theme. Use the book letters of Obsidian or the plain letters of Black in either look.
- The search button is gone. A small field on the History page finds items by name. Ctrl+F takes you there.
- The light of the menu glides from one page name to the next instead of fading out and in.
- The bar behind the equipment stays centered while tiles grow and has the same margin on every side.
- The sample panel in Settings no longer cuts off the top of the orb.
- Pages without the equipment bar no longer have an empty strip at the bottom when animations are off or you use the keyboard.
- The Aero look has been removed. If you used it, the app opens in Obsidian.

## 1.18.5

- An item that would switch off one of your skills by taking away its Strength, Dexterity or Intelligence is no longer a plain "Wear it". The app looks at the other ring slot too, and says which skill needs what.
- If a skill may have been leveled since you copied it, the card says what its next level could need. Copy the gem in the game and the app updates it by itself.
- Copying a gem, undoing a record and every other short message now use the same card as the verdicts, in all three looks.
- Filling the screen is one smooth movement now, and the page grows with the window instead of staying small in the middle.
- In the Obsidian look a copied skill gem has its own picture, cut in the color of the attribute it needs, and its own sound.
- "Upgradable" no longer shows up for things your build does not use, such as a buckler when you fight with two daggers. An item the model clearly turned down is not suggested for currency either.
- Explanations stay with the two items being compared. A dagger is no longer told off for having no Energy Shield.
- Items you have already checked are judged again once.

## 1.18.4

- The app no longer tells you to improve a weapon that cannot catch up with the one you wear. It works out the damage the weapon could still reach before it suggests spending currency on it.
- Items you have already checked are judged again once.

## 1.18.3

- Pages stay where you scroll them. A page with a focused button, such as "Show panel" on the Build page, jumped back up right after scrolling.
- The verdict no longer lies over the item inside the orb when you switch to the compact view.
- "Gain no inherent bonus from Intelligence" now counts. The card shows the Mana you would lose, and the decision takes it into account. The same goes for Strength and Life.
- That line no longer makes the app forget your Resistances and Attributes when you equip the item.
- Spare Spirit is no longer treated as a gain by itself. The card says that it only helps if you add a buff.
- Items you have already checked are judged again once.

## 1.18.2

- **The logo inside the orb is now worked gold**, made of the same metal as the ring around it. It warms up when you touch the orb and glows softly while you wait for an answer.
- Pages scroll smoothly with the mouse wheel. The background stays still, before it moved along with the page and jumped back.
- Changing the page no longer shows parts for a moment that do not belong there: the orb in the upper left corner, a grey scroll bar, or a half built page.
- The glow around the panel in the game ends smoothly. The line around it used to jump in the last moment of the animation.
- In Aero, the Build Guide window has one background from edge to edge, and the background no longer drops out for a moment while the window changes.
- The equipment page no longer plays its animation again when nothing has changed.
- The API key, preview and first start windows scroll cleanly on small screens.

## 1.18.1

- A grey scroll bar no longer pops up at the lower edge of the page, most often seen in the compact view.
- The home page fits the window again when you paste items into a chat yourself. In Obsidian it was a few pixels too tall and could be scrolled for no reason.
- Pointing at an equipment slot no longer makes the title of the page appear a second time behind it, and the name above the slot is no longer cut off.
- The scroll bar stays in place while a page changes.
- In Obsidian, letters such as g, y and p are no longer cut off at the bottom in the compact view.
- If the clipboard does not hold an item, the message now appears in Turkish when the app is in Turkish.

## 1.18.0

- **A new look: Obsidian.** Black glass, old gold, and one orb that holds the verdict. It fills with green smoke for *Equip* and red for everything you should not wear, with your gains and losses on either side. In the game the orb on the card shows the item itself.
- New installations start in Obsidian. If you already use Affixary, nothing changes until you pick it under **Settings → General → Theme**. Black and Aero are still there and look the same as before.
- **The orb is alive when something happens.** The smoke turns, the blow lands, and the letters arrive like hot metal and cool down. Sparks rise for an item worth wearing, the glass cracks and heals for one that is not, and an item to salvage breaks in two. While you wait for an answer, two lights circle the orb. When it is done, everything stands still and uses no processor time.
- **Its own sounds.** Iron, bells, coins, chains and glass in a stone hall. Each verdict has its own, and so do saving gear and pressing buttons in the window. They are made by the app itself, nothing is taken from the game. Turn off the copy sound and all of them are quiet.
- **New icons.** All ten equipment slots are drawn again in worked metal and stand in small arched niches.
- Buttons, tabs, menus, search, forms and warnings are made of the same material on every page.

## 1.17.0

- **A second look: Aero.** A friend asked for the glossy style from the late 2000s, so here it is, with sky, water, grass, bubbles and glass. Switch under **Settings → General → Theme**. The pages, the words and the buttons stay where they were.
- The in-game card changes with it. It becomes a pane of glass with a glow in the color of the verdict, and the animations are the same.
- Black is still the default and has not changed, so nothing is different until you pick Aero. Each look remembers its own accent color.
- The switch is live. One look fades into the other without a restart.
- The sky gets darker behind text, so everything stays easy to read at any window size.

## 1.16.0

- **Two finds, worn together.** A great ring used to be turned down because it cost you 30% Fire Resistance, even when the boots you copied a minute earlier would have covered it. Affixary now adds up both swaps. If the hole is closed and the model prefers both items that way, the card says "Equip together" and names the other item. It works for Resistances and for attributes you are missing, and if you copy the boots last, their card tells you that the ring fits afterwards.
- It looks at items you copied in the last 30 minutes, always two at a time, and only with the decision model. Vendor offers are left out. When a pair looks promising, up to four more questions go to the model, and they count towards your free limit. Affixary cannot see whether you have sold the other item.
- **The biggest hit you survive.** Enter your Life and Energy Shield once on the Build page, and each verdict shows what the swap does to you, for example "Biggest Fire hit you survive ≈6,470 → 3,290". The card stays short with one line for your weakest element. The other elements and the Resistances are in the details. The decision model gets the same numbers.
- The numbers follow your Life, Energy Shield and Resistances. Armour, Evasion and Block are not part of them. After a confirmed swap Affixary carries your Life and Energy Shield on as an estimate, so you do not have to type them again every time.
- **"This verdict is wrong".** You find it under More on the Home page. It saves the item, your gear and the verdict on your computer, without your character name or notes. Nothing is sent. The More menu of the History page opens the file.
- **Better numbers for the model.** After your first swap, or beside a line Affixary could not read, the request showed "?" instead of your new Resistances. It now shows the totals whenever they can be calculated, and a two-handed weapon counts what your off hand loses.
- **Upgradable** is no longer said about an item whose attributes you are far from reaching.
- A bow is no longer refused because of an item in your other hand that would come off anyway.
- The Build page said "Resistances capped" when only one of them was entered. It now asks for the missing ones.
- **The window moves like the card.** A new verdict on the Home page arrives letter by letter and its numbers count up. The same happens when the next goal on the Build page changes or when you put on new gear. Only numbers that changed move. Browsing, menus and shortcuts stay as quick as before.
- When Affixary saves an item you put on, its slot at the bottom lands with a ring of light. Switching characters no longer makes every slot jump.
- The arrows between verdicts now slide to the side you pressed.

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
