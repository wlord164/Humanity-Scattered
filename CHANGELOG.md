# Humanity Scattered • Cumulative patch notes

**0.3.1 — The Living Galaxy** · Windows x64 · Single player · Steam ORION 0.3.2, build 27602014

## 0.3.1 · Fleet performance and AI invasions

### Battles and map transitions

* Ship models now load from read-only views of the validated asset files. Changing camera distance or meeting a new shipset no longer makes a large managed copy of every model before decoding. The game still checks each file and keeps the same detail levels, texture limits and cancellation rules.
* The motion snapshot uses the last visible ship count in that system to size its next table. Every frame still gets its own positions. Combat pilots reuse temporary steering and formation data. Retreat checks reuse working space and recalculate access for each decision.
* Weapon mounts use numeric lookups. Manoeuvring jets avoid repeated temporary vector allocations. The landing preview and field map reuse drawing buffers, with more of the survey and map code prepared while the campaign loads.
* Combat speed, shot timing, fleet composition and world simulation rates are unchanged. Initial loading and paused deployment of very large forces can still take longer than active frames.

### Planetary campaigns

* AI governments can raise troops and assemble transports for a surveyed enemy colony while the fleet contests orbit. Previously, a hostile station or an ongoing battle could stop preparation entirely.
* When a defended approach is blocked, a loaded transport can request a nearby available combat fleet. An order alone does not count as cover. The fleet has to arrive. Normal travel, endurance, repairs, crew and combat risks still apply.
* Troops already in the system can land under fire. Commanders can take an immediate opportunity during combat. Other assaults remain staggered across worlds. A landing grants no orbital control.
* The planner counts landing supplies at the same rate the army receives them. Every five spare parts provide one unit of stores, up to twelve per transport. Low reserves can still lead to relief requests or a delay.
* A charted surface can have an unknown garrison. The AI keeps a reserve for uncertainty and weighs its doctrine without looking up hidden defenders. Failed assaults, prisoners, occupation and liberation remain possible. An empire still needs war, troop transport technology, a legal target and an actual force.
* These decisions apply to eligible AI empires, including successor states. There is no scripted invasion date. The player retains control of manual orders.

### Installing the hotfix

Install the complete ZIP in a new folder. Leave the previous installation and its Profile intact. The simulation still uses save schema 14 and terrain generator 2. Setup does not migrate campaigns. See the [installation and rollback guide](README.md) and [known issues](KNOWN-ISSUES.md).

## 0.3.0 · The Living Galaxy

* **Planetary warfare.** Persistent geography, roads, ports, fortifications and supply routes shape the fight for each colony. Choose a landing zone, move formations, reinforce, bombard, repair, withdraw or surrender. Civilian harm, occupation, resistance, liberation and reconstruction continue offscreen. Six colony environments support surface campaigns. Barren, Molten and Gas Giant worlds support orbital work.
* **Fleet combat.** Individual ships pursue, evade and regroup under thrust and turn limits. Firing arcs, staggered beams, projectile flight, point defence, interception and equipment damage affect each engagement. Follow the fight with F8, change shots with F7 and return with Escape.
* **Command and logistics.** Officers, promotions, experienced crews, national doctrine and sensor policies influence combat. Boarding parties fight through compartments. Fuel, ammunition, spares, fatigue, convoys, escorts, rescue, salvage and towing shape the next sortie.
* **Civilian economy.** Merchants and passenger ships carry people and goods. Piracy, underwriting, blockades, displacement and damaged infrastructure affect colonies. Orbital facilities consume supplies and depend on working routes.
* **Politics.** Legislative blocs vote on programmes and disputes. Elections, succession, coups, constitutional crises and separatism can change governments. Fifty founding traditions shape national priorities. Military and civilian losses reach the home front.
* **Foreign affairs.** Claims, guarantees, alliances, proxy aid, espionage and peace conferences connect battlefield control with the final settlement. Networks gather reports and can steal plans or disrupt routes.

## 0.2.0-foundation.1 · State and Fleet preview

* Introduced Free Flight, ten formations, staging, supply and eight named operations. Added campaign pace and display-scale controls alongside revised fleet and empire screens.

## 0.1.0 · First release

* Introduced the human diaspora, fifty playable nations, national leaders and flags, territorial overlays, and a workshop for governments, economies, beliefs and heraldry. Added the separate launcher, installation and campaign profile.

For orders and campaign mechanics, see the [field manual](Files/Living-Galaxy.md).
