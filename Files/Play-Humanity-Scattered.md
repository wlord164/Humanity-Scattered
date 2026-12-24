# Humanity Scattered 0.3.0 · The Living Galaxy

Read the [field manual](Living-Galaxy.md) for surface campaigns, doctrine, the Cabinet and other systems.

This single-player build targets ORION 0.3.2, Steam build 27602014. The HS launcher runs a separate copy at **Play/ORION.exe** with the local mod enabled. Keep Steam running. The original Steam installation and its campaigns remain separate. Use the launcher for HS so the game receives the right save directory.

Read [Fleet orders](Fleet-Orders.txt) for pace, formations, operations and supply. Use a fresh campaign. Keep previous saves in the earlier installation.

## Start a campaign

1. Open [Humanity Scattered](Launcher/Humanity%20Scattered.exe) and choose **Play Humanity Scattered**.
2. Choose **HS / New Campaign**. The menu should show one active mod. The 50 preset nations and their AI opponents are human.
3. Select a nation. For a centrally planned federation, use **01 Union of Socialist Republics**. Mira Valen leads the Federal Party Congress. ORION represents domestic congress government with a council and council succession. The game's Union form is reserved for interstate unions.
4. Choose **HS / Edit Nation and Flag** below the roster. This opens a separate workshop window connected to the game. The ordinary Create New Empire button still opens ORION’s editor.
5. Choose any founding institutions, faith, economic system and identity. The sections under the founding history let you override succession, ship design, homeworld, laws, starting supplies and AI priorities. The remaining settings use the charter defaults.
6. Change flag layers in the workshop. Drag to position and use the corner to resize. Hold Alt to bypass snapping. Select **Apply nation to ORION** to save that one slot and return to the roster. Export saves an SVG separately. From the launcher workshop, apply each nation individually and close the workshop before Play.
7. Set opponents and choose **Start Galaxy**. For the stock USR, the oxygen vote and five-year plans are campaign decisions with resource and political consequences. Delegations vote in blocs. Your charter determines how many votes you need. See [State and Fleet](State-and-Fleet.md) for amendments, cargo deliveries, annual reviews, national disputes and the service register.

## Watching a battle

Open a system during fighting. **F8** starts the automatic camera, **F7** advances a shot and **F8** or **Escape** restores your previous view. The camera leaves time and fleet orders alone.

Laser banks open fire independently, with a longer delay on a cold start. Small emitters pulse at uneven intervals. A sustained beam keeps dealing damage each tick while its lock holds. Every empire uses these firing rules.

Select your fleet to check equipment warnings. A ship with **DRIVE OUT** can coast until the engines restart. A numbered mount has intermittent emergency fire. Bring damaged ships to a working friendly shipyard once the system is safe. See [Fleet orders](Fleet-Orders.txt) for all seven systems.

## Galaxy map

With territories enabled, known nations display flags at up to 38% opacity. Each connected holding fits the full design at its original aspect ratio in the map plane. Field colors extend to irregular borders. Tiny islands and distant holdings can lose detail at screen resolution.

Hover over a known territory to read its full name in a small pixel-font box. Move into empty space to dismiss it. The box does not capture clicks. Use Contacts for diplomacy. To see regional names, turn off territories and enable Geography. System names retain their own map setting.

The tooltip uses [Jersey 10](https://github.com/google/fonts/tree/main/ofl/jersey10) through a font slot in the separate HS copy. Its [license](Integration/Interface/Resources/Fonts/Clay/OFL-Jersey10.txt) is included.

## Saves, updates and recovery

- HS keeps campaign data, the mod and designs in **Profile**. Changing a founding preset changes the mod content used to start new games. If an earlier campaign requires the prior roster, close ORION and use **Roster history** to restore the timestamped version from just before that change. Do not mix HS and vanilla saves.
- **Verify installation** runs the actual simulation with all 50 nations and a memory-only save and reload. The result is in Profile/LastCheck.txt. Setup also checks the two opening USR decisions.
- **Update mod** reapplies the local integration and rebuilds definitions from the HS files while retaining designs. It checks the expected Steam build files before patching the separate copy. **Update launcher** rebuilds the executable from local launcher source. Neither action downloads releases. A future Steam build will need a compatibility check and a new HS build.
- The original portraits and vector art are in Leaders and Flags. Game textures are optimized for ORION. See [vector credits](Icon-Credits.md). Keep your generated game copy and profile private. Multiplayer and Steam Cloud integration are untested.
- ORION writes engine session logs to Local AppData. Back up Profile before changing installations.
