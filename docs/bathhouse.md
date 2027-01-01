# Bathhouse

Build and run a bathhouse. Design: [Bathhouse mod design](https://claude.ai/artifact/2crHg6Fv1FBEdgfAkrdvC8); tracking issue #1. Needs
Meitou 0.28.0 (`gameVersion` `>=0.28.0`, `apiVersion` 9): mod commands and snapshot extras ([Multiplayer](#multiplayer)) are not in 0.27.

## Records

Added in the data phase (`BathhouseMod.EditData`), so there is no generator and no game content in the repo: each record copies a game record
for its look (a stand-in until the mod's models land) and links game items by id. Ids are in `Records/Ids.cs`; never reuse a number.

| Kind | Records | Copies (look) |
| --- | --- | --- |
| Items | Towel, Dirty Towel, Soap, Greenfruit Tea, Teaware, Tea Set, Used Tea Set, Dirty Robe | Fabrics, Fabrics, Foodcube, Greenfruit, Cup, Ceramic Bowl, Ceramic Bowl, Fabrics |
| Armour | Bathhouse Robe (`slot` 5, body: it replaces body armour; the Monk Robe sits in the belt slot, 14, under body armour; `part coverage` 20 on each arm and the stomach, 27 on the chest, so its total coverage is 100 and the clothing bench makes it from one Fabrics; no `ingredients`, which since Meitou 0.27.0 the clothing bench would draw instead, and which would give that bench a second section and its other clothes a fifth of their Fabrics; added to the `armour crafts` of the base game's clothing bench functionality and of whatever functionality the Clothing Bench has in the merged data, since a bench lists only those, and Bathhouse Basics enables it) | Monk Robe |
| Production (function 4) | Towel Loom (Fabrics to 2 Towels), Soap Press (Hemp to Soap), Tea Dryer (Greenfruit to Greenfruit Tea), Pottery Kiln (Raw Stone to Teaware) | Fabric Loom (hemp), Hemp Processor, Biofuel Distillery (Hemp), Cooking Stove |
| Crafting (function 10) | Tea Bench: Tea Set from Teaware + Greenfruit Tea + Water (the Tea Set's `ingredients`; only while the building is hot, Tea works); Washing Machine: a queue of Towel (Dirty Towel + 1/4 Soap) and Bathhouse Robe (Dirty Robe + 1/4 Soap) washes, 1 h each (`production time`; the towel's `ingredients`, for the robe the machine's `consumes`; output holds 10 towels or 1 robe) | Cooking Stove, Sake Still |
| Power | Steam Boiler: draws 10, functionality the game's Lights (a consumer with no operator, so the Power switch shows) | Boiler Tank |
| Water | Bathhouse Water Tank: Resource storage limited to Water, as the game's Water Tower; Water Cistern (Water cistern) | Small Water Tank, own model (build cost of the Old Water Tower) |
| Tubs (Resource storage that takes nothing: `itemtype limit` BUILDING, so only a Shift + right click uses it) | Small Tub (1 seat), Medium Tub (2), Large Bath (4), Oil Bath, Blood Bath (+10 Raw Meat to build) | own model (below), Large Barrels, Booze Barrels, Booze Barrel, Cannibal Butcher Table |
| Service | Massage Bed (bed), Massage Station (Towels only, 5), Check-in Counter (Towels and Soap only, so haulers stock it; grid 12 x 10), Lockers (locks; bathers' clothes only: Resource storage with `itemtype limit` BUILDING and no `limit inventory`, so haulers bring nothing and the player may put anything in by hand; grid 8 x 8), Robe Rack (Robes only: lists Robe and Dirty Robe with `itemtype limit` ARMOUR, so haulers bring only robes; grid 5 x 2 robes' footprints, 10 robes), Towel Hamper (Dirty Towels only), Robe Hamper (Dirty Robes only), Towel Rack (Towels only), Soap Shelf (Soap only), Tea Table (up to four Tea Sets or Used Tea Sets: both listed, grid 4 x 4, four sets' footprints; costs 3 Building Materials, 1 Iron Plates, 4 Fabrics), Tea Shelf (Greenfruit Tea only), Teaware Shelf (Teaware only), Tea Set Cabinet (Tea Sets only), Used Tea Rack (a machine: Tea works), Review Board | Bed, Small Table, Shop Counter, Crossbow Locker, Shelf, Small Barrel, Small Barrel, Shelf, Shelf, Small Table, Shelf, Shelf, Shelf, Shelf, banner_traders |
| Decorations | Zen Garden, Wall Art, Tapestry, Statue, Towel Hanger, Tea Set Display, Monkey Wall Art, Okran Diorama, Bonedog Statue, Gorillo Statue | Carpet: Rusty Rug, banner_empire, banner_holy, Emperor Statue, Wall Shelf 1, Wall Shelf 2 |

The Wall Art and Tapestry keep their banners' look but not their build data: the game's faction banners are town signs (an exterior
obstacle, `path mode` 2, 300 Building Materials), so a hanging is interior furniture with `path mode` 0 and costs 2 Building Materials.
The Monkey Wall Art is the same kind of hanging on its own model (`monkey-wall-art.glb`, 3.5 m tall and 3.4 m across, its bottom on
the floor; place it with its back to a wall). The Okran Diorama stands on the floor on its own model (`okran-diorama.glb`, 2.5 m tall, about 3.9 m
wide and 2 m deep), with the Emperor Statue's build data. The Bonedog Statue (`bonedog-statue.glb`, 1.43 m tall) and Gorillo Statue
(`gorillo-statue.glb`, 1.6 m tall) have the Statue's footprint (about 1.1 x 1.0 m) and build data.
The Robe Rack stands on its own model (`robe-rack.glb`, 1.9 m tall, 1.7 m wide and 0.8 m deep) with the Shelf's build data.

Operating trains the stand-in functionality's `stat used`: cooking for the tea dryer (set by the mod; the distillery's is labouring), the tea bench and
the washing machine (the stove's), labouring for the loom and the kiln, science for the soap press.

### Values

Matthew's rule: an item is worth its ingredients plus 2% per hour worked. Worth is the game's trade value (`ItemValue`, value x the category
mult: 0.6, greenfruit tea 0.45); an item with `ingredients` is worth theirs times 1 + `profitability`, so a crafted item's profitability is
0.02 x its `production time`. Base game (**Verified**, `ItemValue` over the load order): Hemp 17, Fabrics 56, Greenfruit 27, Raw Stone 36.
Machine hours an item: 24 / (`output rate` x `production mult`).

| Item | From | Hours | Worth |
| --- | --- | --- | --- |
| Soap | 1 Hemp (soap press) | 4 | 18 |
| Towel | 1/2 Fabrics (towel loom) | 0.5 | 27 (as washed: Dirty Towel + 1/4 Soap, 1 h) |
| Dirty Towel | a Towel less its wash | | 22 |
| Greenfruit Tea | 1 Greenfruit (tea dryer) | 0.4 | 27 |
| Teaware | 1 Raw Stone (kiln), or rinsed from a Used Tea Set (Tea works) | 0.5 | 37 |
| Tea Set | Teaware + Greenfruit Tea + Water (tea bench) | 4 | 100 |
| Used Tea Set | Teaware less its rinse | | 32 |
| Bathhouse Robe | 1 Fabrics (clothing bench) | 3 at quality 50 | 60 at quality 50 (`relative price mult` 0.11; 5 to 237 by quality) |
| Dirty Robe | a robe less its wash | | 54 |

The items and the robe show the mod's own icons, not the copied item's: `tools/make-icons.py` fits each `concept-art/<name>-inventory.png`
(transparent background) into the item's inventory footprint at 50 px a cell as `Bathhouse/items/icons/bathhouse-<name>.png`, and the
record names it in `icon` with `auto icon image` false (the game then takes the file by its bare name from its Icons group, which a mod's
`items/icons` folder joins, as Rebirth's `.\mods\Basic\items\icons\Foodcube.png`). Play copies `Bathhouse/items/` into the deployed mod folder (`PlayDeployAssets`). Rerun it when an inventory picture or a footprint changes.
Item models: `Bathhouse/ItemModels/<model>.glb` (textures at 1024; out of `Structures`, which would make them buildable furniture). The
import makes each a mesh `bathhouse_<model>.mesh` and a MATERIAL_SPECS_CLOTHING `<950000 + 100 x block>-Bathhouse.mod`, block from
`ItemModels/ids.json` (docs/structures.md "Item models"); when the deployed data has that material, the item's `mesh`, `ground mesh` and
`material` point at them (`ItemRecords.WearOwnModel`), else it keeps its stand-in's look. The robe keeps the Monk Robe's: a worn model needs
the body skeleton.

Every building is in the build menu's own `BATH HOUSE` category (`RecordKit.BuildCategory`); each shows there once its research is done. Each
building's description says how to use it (what it needs, which staff job its panel offers).

Own models: `Bathhouse/Structures/<piece>.glb` with a `.json` (`research` `none`, so only the piece shows in the build menu); Play's structure
import turns each into a building (docs/structures.md) and the piece copies its look when the deployed data has it (`FurnitureRecords.OwnLook`,
ids in `Ids` from `Structures/ids.json`), else the stand-in. Each model is scaled evenly to the `height` in its `.json` (mesh collision): the art prompts' size (docs/art-prompts.csv)
times 1.2, since pieces at the prompt's size looked small in game. Off-size exports are first rescaled to the prompt's size; `statue-1` leaves
room for more statues. A machine on its own look keeps its stand-in's build cost and power draw
(`MachineRecords.KeepCost`). The massage bed keeps its stand-in's functionality, inventory and `output rate` (`KeepWork`). A copied model carries no use
nodes (NODE_USE 1183-gamedata.base, node type 4): a bed without one is lain in at its origin facing its way, a machine without one is worked
from anywhere within its functionality's `use range` of its origin. The game's Bed lies along local X with a node beside each long side
(z ±12.2, the second turned 180°) and a sleeper lies along X (**Observed**, Matthew's game: on the model turned along Z the customer lay
across it); the two nodes face opposite ways (node yaw - 90), so the side a sleeper comes from decides where its head goes. So the massage bed's model lies along
local X (`yaw` 0, head rest at -X) and keeps only the Bed's -Z node (`KeepUseNodes`; Forgotten Buildings' Bed with Pillow keeps the same one), so every sleeper lies the same way. The node sits 0.5 m above the Bed's
(`LieRaise`): at the Bed's height the customer lay sunk into the higher mattress (**Observed**, Matthew's game). 
- **Work spots** (`WorkSpots`): every tub, machine and service store on its own model gets two use nodes in front of it (local +Z, the model's
  front), 6 units (0.6 m) past its front face as measured on the model at its finished height and 3 units either side of its middle, turned -90°
  as the game's own front nodes are (the Shop Counter's and Cooking Stove's at +Z), so their marker (local -X) points back at the piece: the build
  ghost's green arrow. Two, because the game takes a machine's position marker from its use nodes only with two or more and otherwise works it
  from its origin (`Building::getPositionMarker`, MeitouClient docs/game/buildings-production.md; Meitou 0.23 follows it, and with one node the
  tea bench's operator stood inside it). The machines' functionalities have `use range` 10, so operators walk up to the nearer node instead of
  stopping anywhere near the origin. Staff take and put goods, and bathers step in and out of a tub, at the same spot. `WorkSpotTests` measures
  each own model in `Structures` (half its depth at its `.json` height) and fails when a worked piece has no measured front or its front falls
  short of its model's. The check-in counter gets a third node behind it (local -Z, as far out, turned 90° so its marker points at the counter
  too): the clerk's spot (`WorkSpots.Behind`). The ghost hides a blocked node's marker, so a counter too near a wall shows none there.
Model textures are kept at 2048 (base colour and metal/roughness as JPEG quality 92, normal map as lossless PNG): the import bakes 2048 DDS
by default (`textureSize`), so a 4096 source only grows the repo.
The Tea Set Cabinet model came from a 1.6 million triangle export, cut to 130,000 triangles keeping its UV seams (meshoptimizer's
`gltfpack -si 0.08 -noq -kn`; collapsing across seams smears the textures), then its textures were shrunk to 2048; at 55,000 triangles its
cups and pots turned faceted. The original exports stay in Git history (`git show 9e9dcf7:Bathhouse/Structures/teaset-cabinet.glb`). The Teaware Shelf
(29,000 triangles) and Used Tea Rack (9,400) are the generator's own remeshes, textures shrunk to 2048; cutting them ourselves melted
their small pots and cups. The Used Tea Rack is sized by its width (art prompt 1.2 m x 1.2), so its height was 0.73 m; Matthew asked for it 20% bigger (0.88 m). He also asked for the Tea Table 15% (0.55 m), Tea Bench 30%
(1.56 m) and Washing Machine 10% (2.11 m) bigger; their work-spot faces scale with them.

Tubs have no functionality so that no game or mod AI (a town bar's, Fiefdom's residents) sits in them; bathing is the mod's code.

The goals are `AI_TASK`s "Taking a bath" (`enum` 4401) and "Visiting the bathhouse" (4402), classification 3 urgent, targeting 1, added with
weight 100 to the `AI Goals` of every RACE and of the player's faction (204 Nameless), the lists the chooser weighs for NPCs and the player's
characters. Bathhouse keeps task type numbers 4401 to 4409.

## Heated tubs

The system (`Bathing/BathhouseSystem`, at the end of the tick) checks once a game second:

- **Heating** (`Heating`): per building (a piece's parent site), boilers counted as built, switched on (`Machine.PowerOn`, not broken) and lit
  (also `HasPower` and `Active`). The rule, in order: no boiler, all off, none lit, no Water in the building's stores (when Water per day is
  above 0), more tub seats than lit boilers x seats per boiler (lukewarm), else hot. Hot and lukewarm are warm; a tub outdoors is cold. Lit
  boilers drink Water per day each, taken unit by unit from the building's storage pieces (the water tank first in site order); what is owed under
  one unit is saved.
- **Player bathers**: a tub's panel has a "Take a bath" button (`BatheCommand`) that sends the player's selected characters (inspecting a
  building keeps the selection). The next check turns each into a soak; one that cannot go (cold tub, full tub) barks why.
- **Soaks** (`Soaks`): a sent bather holds the first free seat and gets the bath goal's desire (0.75, urgent tier; 0 for everyone else).
  When the chooser starts the goal the bather walks to the tub's work spot (in front, local +Z, Work spots above), is placed in its seat (one at the
  centre, two side by side, four on a square, 6 units out) and rests there (`CharacterTask.Rest`, kneeling and washing: Animations) on row 4401. Warm
  hours count while it sits; it stands up in front of the tub when the soak's length is reached or the water goes cold. A fight or another goal
  gets it out and the goal starts again later (one still in its seat, or whose rest something else ended while the goal held, rests again where it
  sits, without standing up first); an order, leaving the world, a gone tub, being knocked down or not getting in within 3 hours
  (plus the hours soaked) calls it off with nothing earned. Soaks are saved by lasting id; a loaded bather walks back in.
- **After a soak** (full or cut short by cold): the Soothed buff (`bathhouse.soothed`, Good, Toughness +5, Athletics +5 as flat Add terms that no
  other mod's multiplier scales, refreshed by a new soak) for the buff days, every registered Bad status effect removed except those switched off, and a towel used.
- **Towels** (`Towels`): from the bather's inventory, else the building's first store holding one. A used towel comes back dirty at the
  towels-kept chance (`Rng.Hash` of the world seed, the character and the tick), else it is ruined; a dirty one goes into the building's first
  hamper with room, else on the floor. A player's character right-clicks a towel to use it the same way (the dirty one back in its inventory).
- **Robes** (`Robes`): the first time a bather sits down it takes off its shirt, body armour, trousers and boots (`shirt`, `armour`, `legs`,
  `boots`; never the backpack, headgear, belt or weapons, nor a piece locked on or a robe it wears). Each goes into its main grid, else its bag,
  else the first locker of the tub's building with room; with room nowhere it stays on. Then it puts on a Bathhouse Robe from a robe rack
  there, else a locker (robes kept there before the racks). Each piece taken off, and the robe, carries a mark naming the bather (`ItemInstance.ModTag`, saved by the game; a piece's
  own mark is kept behind it). When the soak ends (any end) it drops the robe as a Dirty Robe in the building's first robe hamper with room,
  else on the floor, and puts every marked piece back on from its grids or the lockers (into its grid when no slot takes it, on the floor
  without room); a piece found nowhere is missing (below). One already wearing a robe keeps it, and still takes off the rest. A soak saved before the marks undoes the old way: the robe
  off and its one stowed piece back on. The look is rebuilt from the worn kit as the engine does
  (`SavedKit.LoadoutOf`, `IAppearanceSource.Create`); the engine has no public re-dress call, so the fighter's armour cover catches up at its
  next refresh. Saved with the soak (sidecar version 5 on; `Stowed` is "*" and the count taken off, so a bare "*" counts none missing).
- **Missing clothes** (`LockerTheft`, `MissingGear`): one of the player's people taking a marked piece out of a locker (the engine's
  `IGoodsTakenObserver`, which hears takes from the player's own storage too) is a theft from that bather, unless the bather is of the taker's
  faction. At the next check up to 3 onlookers within `CrimeSystem.WatchDistance` of the locker (alive, awake, not of the taker's faction),
  nearest first, each roll the game's container steal roll (`CrimeSystem.StealChance` with the taker's thievery, the distance and whether the
  onlooker is outside the building) through `CrimeSystem.StealRoll`, until one catches the taker: event 8, a Theft against the bather's faction
  with the bather as victim. A customer that dresses with pieces missing: 20% blames bandits and pays for the visit as usual (the player got
  lucky); the rest leave without paying: 60% accuse the player (quality 0, a complaint's relation lost within the day's cap and 1
  more beyond it), 20% turn hostile (the squad against the player's people near it, as a complaint's fight). A Fiefdom resident accuses instead of attacking and costs no relation.
- **Panels** (`BathhouseUi`): under its Condition bar each piece that works under conditions or with other pieces shows bars (`PanelBars`,
  worked out in the check): a tub Clean with its clean uses left over its seats, or Dirty with none (`TubCare`), or Scrubbing while its scrubber
  works, filling 1/10 to 10/10 with the scrub's progress (`Staff.ScrubProgress`), Water (hot full, lukewarm half, cold empty; seats taken over seats) and its
  scrubber; a boiler the hours its building's Water lasts the lit boilers (Water x 24 / (lit x Water per day)) and the seats they heat; a tea
  bench and a used tea rack Steam boiler (lit, none, switched off or no power) and Water, which they need (Tea works), the rack also its rinse
  and the Teaware in its output; a massage bed its customer's massage hours left, its station's attendant (Dexterity as the bar) and
  towels; a massage station its bed, attendant and towels; a tea table its set and tea server; a water cistern its Water stored and carrier.
  The bars go through the engine's building panel bars (`UiRegistration.AddBuildingRows`, `ConditionBars`). A tub also shows the bath button; a boiler its building's
  heat and one switch per Bad status effect of any mod (the first four) for whether soaks clear it. The switches are saved with the game.
- **Debug row** "Bathhouse: tubs and bathers": each building's heat and each soak.

## Steam

`EffectRecords`, `items/particles/bathhouse_steam.pu`. Each tub and the boiler carry an EFFECT instance (type NONE, copied from the game's
`small- smoke3_small`) naming one of the mod's ParticleUniverse systems: a faint steam rising from a box the size of the tub's water, just under
its rim, and a plume from the boiler's top. The game reads every `.pu` in a mod's folders, so the script ships in `items/particles` (deployed
with the item icons). The systems use the base game's `kenshi_smoke1` material (alpha-blended, not cut inside buildings) tinted white. Meitou
runs a player building's effects whenever it is complete (engine `docs/formats/lights.md` "Effects on buildings"), so a cold tub steams too:
following the water's heat needs an engine hook.

## Tea works

`Bathing/TeaWorks`, stepped in the slow check right after the heat. Both pieces work only in a hot or lukewarm building (Heating), like the tubs.

- **Used tea rack** (`MachineRecords.Rack`): a machine like the game's auto-looms: its functionality copies the well (`function` 4, max
  operators 0, so unattended and given the Auto-Haul jobs), `consumes` Used Tea Set 20 (rate 100) and `produces` Teaware 20, no storage grid.
  The building's `output rate` 0 keeps the engine from running it; the check moves one Used Tea Set from its input to one Teaware in its output
  each game hour while the building is warm (the output's progress shows the rinse), and waits while the output is full. The Tea server loads
  used sets into its input; a hauler on its Auto-Haul job fills the input and carries the Teaware to a storage that takes it (a teaware shelf).
- **Tea bench**: its first queued craft does not advance while the building is cold (its progress is held at the last check's value). The
  engine draws a bench's ingredient sections as its operator works, so a cold bench also gets each section's items and level back to the last
  check's (`TeaWorks.GiveBack`; a section loaded since keeps what it has). Without that, a bench in a building with no boiler ate its
  ingredients and made nothing (**Observed**, Matthew's Settlement Test, issue #124).
- Neither the rinse hours, the held progress nor the held ingredients are saved: a load restarts the current rinse hour.

## Customers

`Customers/Clientele`, stepped in the same check after the soaks.

- **Kinds** (`CustomerTypes`): key, squad template, faction, price tolerance, rowdy, rank needed ([Rank](#rank)). Drifters (3950-gamedata.base, Drifters,
  1.0), traders (1161, Traders Guild, 1.0), bounty hunters (5337, 1.0, rank 2), Shek (51336-rebirth.mod wandering duelists, 1.0, rowdy,
  rank 2). Skeletons (1.2), crab raiders (rowdy), nobles (2.0) and cannibals (1.5, rowdy) have lines (rank 3) but no source yet. Townsfolk (1.0) are never sent: they are Fiefdom's residents ([Fiefdom](#fiefdom)). Demand (the least quality a kind leaves without complaining) is tolerance / 4.
- **Groups** (`Spawner`): every hours-between-customers setting, from 6:00 to 22:00, at most 2 groups at once, when the bathhouse is open with
  a finished open counter in a building with a warm tub, or an open tea table of the player's stands (the one nearest the counter within 3000
  units, else the first). What the group comes for (`VisitPlans`, `Rng.Hash`, saved with the group and each visit from layout 11): with both
  open, 75% tea then a bath, 12.5% a bath only, 12.5% tea only; with one open, that one. A kind whose faction is not hostile to the player's
  either way is picked with `Rng.Hash` (`Spawner.Pick`: 30% from the kinds above rank 1 the rank unlocked, else from the rank 1 kinds,
  drifters and traders; the other pool when one is empty), sized (below), spawned with `SpawnPlatoon` 800 to 1500 units from the counter (the tea table for tea
  only; homed at the nearest town), tagged `Platoon.ModTag` `bathhouse.customers.<n>` (saved by the game: a group finds its platoon again by
  it), held and sent to the tea table's door (Tea visits) when it came for tea, else the counter's front (20 units along its local +Z). Once
  the platoon loads its living people get visits. A group is let go (hold off, `ModSpawned` off, tag cleared, so the game's travel takes it on
  and may despawn it) when every visit is done, its counter (tea table) is gone, or after 24 game hours.
- **Group size** (`GroupSize`, `SquadRecords`): 1 to a cap, rolled with `Rng.Hash`. The cap is the most-bathers-per-group setting (3) plus 2 a
  rank past 1 (`GroupSize.Unlocked`), or the review board's lower limit, at most the tub seats in the counter's building (for tea only, 4 a tea table in the table's building) plus 2 and at
  most 12. Each spawnable kind's game template has a copy
  per size 1 to 12 (ids 1000 + 100 x kind + size): its leader, AI packages, faction and dialogue, plus size - 1 of its first `squad` member (the
  leader's record for the Shek duelist, which has none), no animals or other lists, and `dont multiply`, so the world's Squad size setting does
  not change it (engine `SquadFactory.Count`).
  A group whose platoon disappears is posted and the next may set out at once. A held stand-in takes part in Meitou's off-screen fights
  (Settings > Advanced > Fights far away, on by default), so a group can be wiped out on the road; kept on purpose (README).
- **Order of a visit**: tea (when it came for tea; paid at the table), then at the counter check in and bathe, massage (optional), pay.
  Counters, tea tables and massage beds each have an open switch on their panel (`OpenPieceCommand`, saved): a closed counter gets no bath
  groups and sends its arrivals away, a closed table gets no tea groups and seats nobody, a closed bed is not offered.
- **Check-in**: the visit goal (desire 0.7) walks the customer to the counter's front and stands it there. It checks in when one of the player's
  people (not a customer) stands within 80 units of the counter and a tub in the building is warm with a free seat. It gets a Towel and a Soap when each is found
  in the counter, else in a store in its building (`Stock`; they may come from different stores), and bathes without one that is not. It takes
  the price (below: the bath plus the towel and soap it gets), a Soap is used up and a Towel goes into its inventory (it dries with it), and it
  is sent to soak. After waiting 2 hours it leaves with a complaint; closing the bathhouse sends arriving customers away.
- **Prices** (`Pricing`): bath (small 45, medium 60, large 75, oil 90, blood 120 cats), towel 27, soap 18 (the items' worth, [Values](#values)), times the reputation factor (1 until
  milestone 5) for the suggested price. The counter's panel sets each service to 50, 75, 100, 125, 150 or 200% of it. A customer takes a visit
  price at or under tolerance x suggested; above it with chance e^(-8 (ratio / tolerance - 1)), 13% at a quarter over, else it leaves.
- **Quality and payment** (`Quality`): 1 less 0.5 x the lukewarm share of the soak, 0.15 a game hour waited (at most 0.3), 0.3 for a soak cut
  short by cold, 0.2 for a dirty tub, 0.1 without a towel, 0.1 without soap, 0.1 without a robe, plus 0.01 for each finished decoration in the tub's building (`Decorations`: review board, zen garden, wall art, tapestry, statue, towel hanger, tea set display, monkey wall art, Okran diorama, bonedog and gorillo statues, and every building listed under `enable buildings` by a research named "Interior Decorating Items and Houseplants", trimmed and ignoring case, as Universal Wasteland Expansion has, read from the loaded data; at most 0.1) and 0.1 for each step up in bath size (`Quality.SizeBonus`: medium, oil and blood +0.1, large +0.2), never above 1. At or above 0.8 the customer owes the full price, below it price x quality / 0.8. Check-in prefers a
  clean tub. After a good enough soak it may take a massage, then pays what it owes (added to the money of the faction whose counter it came to, and posted to that faction).
- **Tea visits** (`TeaVisits`, phase `TeaWaiting`): a guest come for tea walks to 60 units outside the first door of its tea table's building
  (along the door leaf's way through, on the side away from the building's middle; in front of the table when it stands outside or the door's
  place is unknown) and waits there while no seat has a Tea Set. As soon as the nearest open tea table of the player's within 3000 units of
  its table has a free seat and a Tea Set for one more customer (`TeaTables`: four seats, one per edge, at the work spot's distance; each
  customer holding a seat holds a set), it takes the tea price (the same chance rule, ratio = percent / 100) or goes without. After 2 h
  waiting at the door, or with no open tea table, it goes without: one come for a bath too walks on to the counter, one come for tea only
  leaves (a complaint after the wait, refused at the price, else a failed visit).
- **Tea**: the visit goal walks the customer to its seat, where it sits on the floor facing the table (`CharacterTask.Rest` on row 4402, as in a tub; drawn cross-legged, see Animations) only
  while a Tea Set is on the table, and drinks for 0.5 h. Then one set becomes a Used Tea Set on the table, the
  tea's price (100 cats suggested) is owed and paid there, listed on the review board as a visit of its own ("tea"); then it goes on to the
  counter to check in when it came for a bath too, else leaves happy. Waiting more than 2 h for the set is posted once; after 4 h it goes on
  without. 15% of drinks (seeded per customer and tick) breaks the set instead: no Used Tea
  Set is left, a message names the customer, and it offers to pay 37 cats for it (added to what it owes). Finding the table's sets gone on the way, it
  goes back to wait at the door; not sitting there within 1 h, the table gone or closed, or (seated) no set and no server, it goes on without.
- **Massage** (`Massage`): each massage bed is paired with the nearest massage station in its building within 50 units (5 m) of it. With a free
  bed (one whose bed fixture no other visit holds, and whose station somebody holds the Massage attendant job at) and the massage price taken, the customer walks to the bed (visit goal) and lies in it
  (`EnterBed`). While the station's Massage attendant (Staff) stands within 40 units of it and it holds a Towel, each hour pays 300 cats suggested x the attendant's pay
  factor: 0.1 at Dexterity 0 rising evenly to 1 at 100, x 1.2 in a Bathhouse Robe, never past 1. Each hour worked with a customer
  on the bed trains the attendant's Dexterity by 0.5 on the game's curve (about a third of a level an hour at 20). After 1 hour massaged, or 1 hour lying with nobody at the station (or waiting for the bed), it gets up and pays
  the soak, the tea and the massage so far; a full hour massaged gives the Massaged effect (`bathhouse.massaged`, Good, no stat change, 6 h,
  refreshed by a new massage) that other mods read by id; a massage worked at all uses one Towel from the station, which goes to a hamper as a Dirty Towel.
  The station is a towel store of 5, not a machine: the game's operate job ran any machine with towels in it, and nothing lets a mod hold a
  machine idle (`ProductionSystem.HasWork` asks power, health and supply only).
- **Limited storage** (`FurnitureRecords.Limits`): the hampers, racks, shelves, cabinet and tea table are the game's Resource storage with a
  `limit inventory`, so haulers (who fill the nearest store that `Accepts` an item) never put other goods in them. The game makes a store limited to
  one item one cell of that item's footprint (engine `MachineData.StorageGrid`), and a limited store's stack starts from 1 times its `stackable
  bonus mult` (engine `Inventory.LimitOf`), so the mult is the capacity (`FurnitureRecords.Capacity`: hamper, towel rack and tea shelf 50, soap
  shelf 100, robe hamper and the teaware and tea set stores 20; the robe rack has its own grid, Records), as the game's own (Storage: Hemp 250, Water Tank 100).
- **Private beds** (`PrivateBeds`): only customers and the player's orders use a massage bed. Every game bed search (sleeping, "Sleep when
  injured", rescuing or putting someone in the nearest bed, NPC sleep, rented beds) passes over a bed `FixtureRegistry.Reachable` refuses for
  the searcher's faction, so each massage bed is marked unreachable for every faction (`MarkUnreachable`, until the end of the next 24-hour
  period, renewed each period and after a load). A use-bed or put-in-bed order naming the bed, and the customers' `EnterBed`, do not ask.
  Not covered: the engine's `SquadAutonomy.HomeBed`, which gives a code-mod-autonomous player squad the beds of its assigned home in creation
  order without asking. Fiefdom orders its inn guests and guards into a building's free beds by id, passing over the marks, so each check gets
  anyone in a Fiefdom-tagged squad out of a massage bed unless they are a customer (`PrivateBeds.Evict`). The bed heals as the game's Bed (its stand-in's `output rate`, 8); while someone works its station (`BedHealing`) the mod adds 3 times what
  the game healed of each part since the last check, out of the part's treated damage, so it heals 4 times as fast. No chair
  of the mod has the Chair function (17) or a chair spot, so "Sit when idle" never picks one.
- **Complaints** (`Complaints`): a quality under the kind's demand (or a long wait) pays nothing; the customer's faction loses relation per
  complaint towards the faction whose bathhouse it visited (`PlayerRelations.Add`), at most the daily cap per pair of factions. With the fight
  chance (twice for rowdy kinds) it picks a fight: its squad gets a TEMP_ENEMY tag for each of that faction's people within 300 units, never
  the faction.
- **Barks** (`Barks`): two lines per kind for getting into a tub, cold water, a complaint, leaving happy, the price and a fight; townsfolk also
  for coming in after work. English only (the
  engine has no translation catalog for mods).
- **Panels**: the counter has its clerk button, a check-in line ("ready" with the towel and soap it has, or the first of clerk, warm tub, scrubbed tub it lacks;
  tooltip: the fix) and the ledger button; the counter, tea table and massage bed their open switch; the tea table and the massage station have their price line; the review board shows guests of the
  last three days (and their daily average), those ever, failed arrivals and the reviews button. The building panel holds about six lines, so
  the details are in the **ledger** window (`CounterLedger`, the HUD overlay, 1600 pixels wide, narrower on a screen under 1640 so 20 pixels stay free each side, never under 900; the extra width goes to the tables' last column) with three tabs. The
  ledger button opens it on Counter, the reviews button on Reviews; either again, or Close, closes it.
  - Counter: check-in and its fix, the open switch with the groups and customers under way, each service's price (- and + step it through 50
    to 200% of suggested, with the price in cats) and the latest six payments and complaints (not saved).
  - Guests (`GuestList`): each group on its way (hours since it set out, hours before it gives up), then up to 14 guests: name, kind, what it
    does (walking to or waiting at the counter, going to or soaking in a tub, on a massage bed), hours left (of the wait, soak or massage),
    quality so far by the payment rule and what costs it (lukewarm water, wait, dirty tub, no towel, soap or robe).
  - Reviews: the rank, the last three days' totals and every finished visit, newest first, 16 table rows at a time (Newer, Older). The Why column
    wraps onto more rows instead of cutting; for a soak it names only what took quality off and by how much (`Quality.Losses`, e.g.
    "waited -5%, no soap -10%", or "nothing amiss"), the decoration bonus as one "decorations +N%" and the size bonus as "bath size +N%", since the Quality column shows the total.
- **Rank** (`Standing`, saved from layout 12 with the group limit): 1 to 5. A soak whose score (its quality before the cap at 1, decoration and
  size bonuses included, `Quality.Score`) is at least 1 earns a point; a guest complaining of the soak loses one (never below 0). 10 points
  raise the rank (posted) and start again from 0; a rank is never lost. The review board's panel shows the rank and steps the most bathers per
  group from 1 up to what the rank unlocked (`GroupLimitCommand`, default all of it); the Reviews page shows the rank above the totals.
- **What's new** (GutenStructure docs/whats-new.md): once a world runs, when the mod is newer than the version the player last saw, a window
  lists each release since, from `Bathhouse/changes.json` (newest first). Its X, Esc or a click outside it closes it and keeps the version in
  the hidden setting `SeenVersion`. Each player-facing version bump adds an entry at the top.
- **Thank you** (`ThanksWindow`): once for each player, when a world runs and no mod's What's new window is open or waiting, a window thanks them
  for trying the mod and asks for a review, with the Workshop page and the Discord as links that open in the browser. Its X or Esc closes it for
  good (the hidden setting `ThanksSeen`); a click beside it does nothing, as it comes up while the player clicks in the world. It grows with the
  player's text size and fits its rows to the measured text.
- **Waiting status** (`GuestWaits`, `WaitingStatus`): selecting a waiting guest shows the character panel's status box "Waiting: check-in"
  (at the counter), "a seat at the tea table" (at the tea house door), "a massage bed" (beside a taken bed) or "the attendant" (lying, not yet
  rubbed), with the game hours left before it gives up (2 h at the counter and the tea door, 1 h for massage). It needs the engine's
  `UiRegistration.AddCharacterStatus`, found by reflection; on a game without it nothing shows. A game status (slave, bounty) wins.
- **Guest book** (`GuestBook`): every finished visit of the last 72 game hours: time, name, kind, outcome (paid, complained, refused the
  price, failed to arrive) with the cats, quality and reason. Failed: a group gave up on the way (24 h) or was lost, a guest was hurt on the
  way in, gave up before reaching the counter, found the bathhouse closed or its counter gone, waited too long or never got into its tub. It
  also counts guests who ever soaked (paid or complained). The daily average is over the days the record covers (one to three). Saved in the
  sidecar (version 6), not hashed.
- **Debug rows**: "Bathhouse: tubs and bathers" lists groups, visits, staff errands and used tubs with their uses; "Bathhouse: send customers (kind)" sends a
  group now; "Bathhouse: send tea customers (kind)" sends one come only for tea, to the open tea table nearest the counter (or any).

## Staff

`Staffing/`. Six mod job types (`AddJobType`, 4403 to 4408), each in the character's job list on the piece it was given at: the piece's panel
button "Assign selected: <job>" (the panel's first mod line, as lines past the panel's edge are clipped) gives it to the selected characters (a character may hold a job type at several pieces, each job working its own piece, once per piece); the jobs panel shows and removes it and the game
saves it. Each job is also offered (`AddJobOffer`, `StaffRoles.Offer`): the piece's right-click menu shows "Work as: <job>" to selected people, and
other mods read the offers, so Fiefdom's Work tab can staff them. A player's Shift + right click on a tub or the cistern works too, with no
engine hook: the game gives its Hauling to job (124) at a tub, a storage, and Operating automatic machinery (152) at the cistern, and the system,
which gets the same `AddJob` command after the game's production, puts the scrubber's or water carrier's job in its place in the list
(`StaffRoles.TakeClick`). Only that command converts, and not for a squad the player does not lead (`Squad.Independent`), so the hauling jobs
other mods give stay. At the counter and the massage station, which take goods, the click stays the game's Hauling to. `Staff` is the jobs' `IJobSource`: when the chooser asks, the job's plan (`Plans`) gives an errand of stops (walk there, work for a
time, then move goods, re-checking they are there); the errand runs on the job's row until done, then the chooser picks again. Errands are not
saved: a loaded staff member plans again.

- **Clerk** (counter): stands at the counter's node behind it (Work spots), facing it, for an hour at a time, so it is staffed. Between guests
  (no visit walking to that counter or waiting at it, `Clientele.Expects`) it stocks first, a trip at a time (`Plans.Restock`): towels to the
  building's massage stations (5 each), then towels and soap to its counter (10 of each), from the building's other stores (not a hamper), leaving
  the last 3 soap for the washing machine; what is left over goes back to a towel rack or soap shelf. A guest coming calls it back from a trip. One
  clerk works each counter: for other holders of the job it has no work until that clerk leaves, so they go on to their next jobs.
- **Massage attendant** (massage station): stands at the station's work spot, 0.1 h at a time, while someone lies on a bed paired with it and it
  holds a Towel; otherwise it has no work and the next job in the list runs. Only the attendant running the job at that station counts for it
  (an attendant at the next station within reach does not).
- **Tub scrubber** (a tub): scrubs the tub its job is at once it was used and nobody soaks in it: it walks to the tub's front, steps in and
  scrubs at the tub's centre, and steps back out when done or called away (`Leg.WorkAt`). 0.75 h for the whole tub (the blood bath 2 h), rounded up to
  whole loops of the floor scrub clip (Animations), which it plays meanwhile. A tub has one clean use per seat; each soak in it that ends uses
  one, a scrub gives them all back (so per bather a large tub is four times as quick to keep clean as a small one), and with none left it is dirty (`TubCare`, uses saved). A bather getting in finds it dirty when the clean
  uses left are no more than the bathers already in it (each of them will use one), so a party filling a fresh tub all get a clean soak.
  Check-in seats customers in the first tub clean for them, else in a dirty tub nobody holds the scrubber job at
  (the visit is worse); a dirty tub with a scrubber is left to empty and be scrubbed (customers wait at the counter, which then reads
  "needs: a tub scrubbed"). The tub's Scrubber bar says what the scrubber is doing: scrubbing, next (scrubbing another tub), waits (bathers
  in it) or busy (another task). Like any job, it runs only
  when no job above it in the list has work: hauling jobs above it keep a hauler from scrubbing.
- **Laundry runner** (washing machine): loads what it carries that the current wash takes; puts carried clean goods away (towels to the first
  towel rack, else the counter, robes to the first robe rack, with room) and dirty goods it cannot load back in their hamper; takes finished goods
  out of the washer to those places; fetches from a hamper only as many dirty goods (up to 10) as the queued washes of the current kind still
  need, since the washer drops what is left in its sections when the next wash takes another item; keeps 3 Soap in the washer from a store in
  the building (not a hamper or the counter). Queue the washes and set Repeat Queue at the washer; it also needs an operator.
- **Tea server** (tea table): puts carried Used Tea Sets in a used tea rack's input; brings Tea Sets (from a tea set cabinet first) to a table with room,
  up to four sets on it fresh and used together; takes a table's Used Tea Sets to a used tea rack with room in its input. The used tea rack rinses them back into Teaware (Tea works).
- **Water carrier** (water cistern): while the cistern has room, draws up to 10 Water from the nearest of the player's wells within 3000
  units that holds some (a machine whose output is Water; never a storage, so it does not undo the haulers filling tanks from the cistern) and
  pours it in.

## Work bars

`Bathing/WorkBars`, set after each slow check (engine `ModTaskBar`, the floating bar the game draws over a character picking a lock). Only the
player's people get one, as with the game's own bars: a bather in the water ("Bathing", hours soaked over the tub's soak length), a Massage
attendant at work ("Massaging", the customer's massage so far over its hour) and a Tub scrubber at a tub ("Scrubbing", the blood bath
"Mopping": time worked over the scrub's hours). The short handling stops and the clerk's shift show none. A bar the check no longer lists is
taken off unless another mod has set its own since. The machines (looms, press, dryer, kiln, tea bench, washing machine) get the engine's own
machine work bar where the game has it (Meitou's Interface setting `Machine work bars`).

## Fiefdom

Compatibility with [Fiefdom](https://github.com/teppuM/meitou-fiefdom) (0.3.1), which needs no reference to it: its residents are
player-faction characters in squads it tags `ModTags["fiefdom"] = "home:<house>"` and gives their own purse (`OwnPurse`, `Squad.Money`).

- **Porters**: Fiefdom gives its porters Hauling to on every storage in town, the counter, massage stations and tubs among them, and gives a missing
  one again. Bathhouse before 0.6.0 turned those into staff jobs, and a clerk always has work, so the porter's other jobs never ran. The first
  check after loading a sidecar older than version 14 takes the clerk, scrubber, massage and water jobs off everybody in a Fiefdom squad
  (`StaffRoles.FreeTownsfolk`); Fiefdom gives its Work tab's own again.
- **Work**: its Work tab lists the staff jobs from `AddJobOffer` and gives them with the game's job list, so a resident works them as a player
  character does. A resident holds its post's job only on shift (day 7:00, night 19:00). Tubs have no functionality and the massage bed is a
  Bed, not a machine, so neither is one of its work posts.
- **Patrons** (`Residents`, `Clientele.Invite`): from 19:00 to 23:00, while the bathhouse is open, each check invites at most one resident to an
  open counter that is staffed and has a warm free tub, while no other resident is still walking in. The resident must be of the counter owner's
  faction, alive and up, hold
  no job (off shift), stand within 3000 units of the counter, have that tub's visit price in its household's purse and not have come in the
  last 24 game hours (not saved). It says a "relax after a hard day's work" line, gets a visit in a group of its own (`bathhouse.residents.<n>`,
  kind `residents`, no platoon; outside the 2-group cap) and goes through the visit as any customer. It pays from its household's purse (as much
  as is in it) into the counter's (a tub sent to: the tub's) owner's money; an unhappy one leaves without paying but costs no relation and never fights. A resident on a visit
  does not staff the counter.
- **Paying for everything**: a resident takes tea, a massage or a bath at check-in only when its household's purse holds the whole bill so far
  (what it owes plus the new price); check-in turns away one that can't pay. A resident the player orders into a tub pays that tub's visit
  price from its household's purse (as much as is in it), booked in the ledger as "sent to soak". Any customer turned away at check-in after
  tea pays for the tea.
- **Visitor draw** (`FiefdomDraw`, Fiefdom 0.8.1): a player town with a built check-in counter (its own town, or its parent building's) gains
  Fiefdom visitor draw equal to two staffed single-category shop counters, 2 × 1.25 = 2.5, however many counters it has. Fiefdom sends a group
  every `VisitorHours / (1 + 0.35 × draw)` hours (at least 3), up to `1 + floor(draw / 2)` groups at once (at most 4), and fills each visitor's
  purse by draw. A Harmony postfix on Fiefdom's `FiefdomSystem.VisitorDrawOf`, found by name in `Initialize`; without Fiefdom nothing is
  patched, and a Fiefdom without that method only gets a log line. Fiefdom's town window still lists only its own shops and inn.
- **Beds**: Fiefdom counts any bed in a Home building as a resident's bed, the massage bed included; a bathhouse building should not be marked
  Home or Guests. Its own people are got out of massage beds (Private beds, above).

## The Wasteland Remembers

`Customers/WastelandLink`. When The Wasteland Remembers (TWR, `LivingWastelandMeitou`) is installed, the bathhouse tells it three moments
through TWR's public `WastelandApi` (version 2 or later: `Note` for the squad's History, `Report` for town gossip), found by reflection,
so Bathhouse never depends on it; without TWR nothing happens. Gossip goes to the placed town nearest the counter within 4000 units
(none farther out), under the kind `bathhouse` and source `bathhouse`. The texts are `WastelandMoments` (tested):

- **First paying guest** (the guest book's first paid visit): a History line and gossip that a bathhouse has opened past the walls.
- **A fight** (a guest who picked a fight instead of paying): a History line and gossip about the brawl.
- **A group lost on the road** (never made it): gossip only.

A call that throws switches the link off for the session with one message.

## Water cistern

The game's haulers draw only from machine outputs, never from a storage (`ProductionSystem.HaulSource`), so a Water Tower or water tank never
feeds a Hauling to job. The Water Cistern is a machine instead: its functionality copies the game's well (`function` 4, max operators 0, so it
runs unattended) without the well's world resource, with `output rate` 0 so it makes nothing, and its output holds 200 Water. Haulers fill
water tanks and the tea bench from it as from a well (**Verified** in the headless harness on the Settlement Test save: a Water Tank hauler
drew 30 Water out of it). Its Water carrier keeps it full; its panel shows the Water stored and the carrier. Its model is
`Structures/cistern.glb` at 1.8 m (`cistern.json` `height`), marked outdoor (`is exterior furniture` only). That does not keep it
out of buildings (the game refuses only a rain collector indoors, `function` 26; MeitouClient docs/game/buildings-production.md), so the mod's
placement rule (`Cisterns.Placement`) refuses it on a building's floor or snap node with the game's text "Must be placed outside or on a
roof."; the ground and a roof or wall top stay allowed. A new height moves its front face, so `WorkSpots` `Faces` (5.0 at 1.8 m, half the
model's depth) scales with it.

## Animations

`items/animations/bathhouse_male.skeleton` / `bathhouse_female.skeleton` hold the mod's clips on male_skeleton / female_skeleton bones. The data
phase adds an ANIMATION_FILE (`96-`) naming them and links it to every race on the human skeletons (`AnimationRecords.OnHumanSkeleton`): a
`male mesh` under `data/character/meshes/` (humans, shek, hivers, skeletons, fishmen; not the Hive Queen) or a fitted body in any mod's
`items/races/` (Kenshi Races' convention), and a disabled COMBAT_TECHNIQUE per clip, so no fight picks it. It logs how many races it linked.
Only races loaded before Bathhouse get the clips: Kenshi Races makes its races in its own data phase, so Bathhouse goes below Kenshi Races and
its race packs in the mod list, or their characters scrub, bathe and sit at tea standing still.
- `bathhouse_tea_sit` (`95-`, 2.5 s loop): a customer sitting at a tea table plays it as a mod combat move (`BathhouseMod.TeaSitMove`, from the
  sitters `Clientele` publishes each step), cross-legged facing the table. Meshy's Sit_Cross_Legged_on_Floor retargeted onto both skeletons
  with the Motion Lab (Meitou-Modding-Ecosystem/PZAKenshiMotionLab, `rig --reference`, then `motionlab.kenshi_export`), played in place.
- `bathhouse_bath_enter` (`97-`, 1.3 s) and `bathhouse_bath_wash` (`98-`, 6.37 s loop): a bather in the water (`Soaks.SeatedSince`, published
  at each sit-down and serial step) holds the kneel's first pose for its own share of 0.8 s (`AnimationRecords.BathDelay`, from its character
  id, so bathers who sit down together kneel and wash out of step), then plays the kneel once, then the wash on a loop until it gets out
  (`BathhouseMod.BathMove`, `AnimationRecords.BathFrame`); sitting down again kneels again. From the Kat-Lon rig's 10 s `Bathing_Loop`
  (Bip001 bones renamed to Mixamo roles, retargeted like the tea sit): the kneel is 0 to 1.3 s, the wash 1.3 to 7.67 s, the pair whose
  poses match best after the kneel; its last 0.5 s blends into the frames before 1.3 s, so its last key is its first pose and the kneel's
  last key is the wash's first.
- `bathhouse_floor_scrub` (`99-`, 4.97 s loop): a tub scrubber at work (`Staff.ScrubbingSince`, published each serial step) kneels and scrubs
  the floor from the tick it started (`BathhouseMod.ScrubMove`, `AnimationRecords.ScrubFrame`); a scrub lasts whole loops
  (`AnimationRecords.WholeScrubs`), so it never ends mid-stroke. From the cat lady rig's `Floorscrubbing`, retargeted like the tea sit, its last
  0.5 s eased into its first pose. No soap in the hand: the code-mod API has no held prop for an animation.

## Research

All in the Crafting list, no cost: Bathhouse Basics (level 1; loom, press, washer, boiler, water tank, water cistern, small tub, counter, lockers, hamper,
rack, robe rack, robe hamper, soap shelf, robe), then Hot Baths (medium and large tubs, review board, decorations), Massage, Tea Service (dryer, kiln, bench, tea table, tea shelf, teaware shelf, tea set cabinet, used tea rack, display)
and Oil Baths (level 2), and Blood Baths after Hot Baths (level 3).
Bathhouse Basics also enables the Towel and Bathhouse Robe washes, Tea Service the Tea Set (`enable item`): a bench lists and makes only
the crafts a finished research has enabled (MeitouClient `ProductionSystem.CanCraft`, the original's bench too), so without it the washing
machine and the tea bench show no recipe.

## Multiplayer

In a shared game every clan runs its own bathhouse (`Played`, `Customers/Business`, `Network/`), as Open Arms does:

- **Businesses**: open switch, prices, next group, latest payments, review book and rank are kept per faction (`Clientele.Of`). Each played
  faction gets groups at its own finished open counter or tea table (`Spawner.OpenCounter`, kinds at peace with that faction), staffed by its
  own people; a group remembers its owner, and the owner gets the money, the messages, the rank points and the complaints' relation loss.
- **Commands** (`Network/Commands`): every command is registered with a codec and a server check. Bathe, open piece and assign staff need a
  piece the sender's faction owns, and send only the sender's selected characters of the piece owner's faction (the seat's selection on the
  server); open, price and group limit change the sender's own business; the debuff switches any seat (shared by all, like the settings); the
  debug send-customers row only the host. A price or staff command naming a service or role the mod does not have is refused.
- **View** (`Network/BathhouseView`, snapshot extra `view`): the system builds it once a game second (pieces, bars, check-ins, closed pieces,
  kept debuffs, waiting guests, each faction's counter, guest list and reviews), `ViewSource` publishes it and `ViewFeed` takes it from the
  shown snapshot. Every panel line, bar, ledger page and status box reads it, never the system, so they work on a joined player's game; the
  ledger and review board show the viewer's own faction's business. Text built on the server (guest list, ledger lines) is in the host's
  language.

## Panel order

On a Meitou with `UiBuildingAction.Priority` (set by reflection, `Bathing/PanelOrder.cs`), every Bathhouse panel line shows above other mods'
building panel buttons (priority 10), in its own order. Without it the lines keep load order.

## Settings

`BathhouseSettings`, on the Settings screen's Mods page: seats per boiler (4), Water per boiler a day (2), soak length by tub (small 2 h,
medium 3, large 4, oil and blood 3), Soothed buff (3 days), soaks clear debuffs (on), towels kept (80%), hours between customers (6), most bathers per group (3),
relation lost per complaint (1), most relation lost a day (5), fight chance (5%). Prices and the open switch are on the counter, saved with the
game (sidecar version 14, which holds what 13 did and says the Fiefdom porters are freed (Fiefdom); 13 saves a business per faction and each group's owner (older sidecars' one business goes to the host's faction at
the first step); 10 saved each tea customer's seat; 9 saved each used tub's uses (older sidecars' dirty tubs come back with none left); 8 added the closed pieces and tea before the bath; 7 added the visits' tea; 6 added the guest book; version 2 reads with tea and massage at 100%, before 4 visits had a towel and soap).

## Tests

`Bathhouse.Tests/RecordTests` applies the records to the installed game (`KENSHI_PATH`; skipped without one) and checks links, machine data,
research, the goals' lists, the customer kinds' squads and factions and that each bather template makes its size at any Squad size.
`BathingTests` checks the heat rule, the bath and floor scrub clips' timing, which races get the clips, seats, the towel roll's split, which effects a soak clears, soak lengths and the sidecar round trip.
`GuestBookTests` checks the record's pruning, summary and round trip; `LedgerTests` the ledger's tabs, pages and fit. `NetworkTests` checks every
command's registration, round trip and server check, a clan's own business, old saves handing theirs to the host, and the view's round trip.
`CustomerTests` checks price acceptance, the group size cap, the price steps, quality and pay, the complaints' cap, demand and the barks.
`WorkSpotTests` checks every worked piece's front against its model, that each use node's marker points at its piece and the clerk's node. `StaffTests` checks tub clean uses (a party filling a fresh tub, the scrub, old saves), the massage skill, the dirty tub's quality part, tea and massage prices and the staff roles. `ClerkTests` runs a world with the
game's own chooser, walking and hauling jobs: the clerk's spot and facing, its stocking, one clerk per counter, what a Shift + right click gives and
the freed porters. `FiefdomTests`
checks who is a resident, the evening, who is invited and the purse payment. `BathingTests`
also reads a version 2 sidecar.

## Languages

The mod's text is in every language Kenshi ships (GutenStructure docs/translations.md): `Bathhouse/Locale/<code>.json` holds one catalogue per
language, embedded in the assembly. `ModText.Register` gives it to the engine for the settings and other engine-drawn texts; other texts go
through `ModText.Get`/`Format` where the mod makes them. A new or changed text needs its line in all nine catalogues (the shared tests check).

