# Known issues and compatibility • 0.3.1

* Windows x64 single player only. This build checks the pack and core from Steam ORION 0.3.2, build 27602014. Steam updates, other overhauls, multiplayer and Cloud synchronisation are outside the supported setup.
* Use a new campaign. Save schema 14 and terrain generator 2 belong together. Older campaigns need their original installation. Changing a founding roster or pace mid-campaign can prevent a clean resume. Use Roster history with the game closed to restore a prior design set.
* Fullscreen 2560 × 1440 at normal interface scale is the tested presentation. Larger interface scales, particularly 150%, can clip controls. Reduce the scale if a panel is cut off. Thin islands and small flags lose detail at distant zoom.
* Initial campaign loading, opening a system and deploying a very large fleet while paused can take longer than active combat frames. Simulation cost and save size grow with settlement, wars and traffic.
* Autonomous invasions occurred in fresh campaigns without player intervention. Many wars can still end without one. Survey coverage, military policy, lift capacity, safe routes, reserves and the defenders all matter. A carrier can be intercepted before it lands.
* The hotfix removes a major source of allocation spikes during model loading. Occasional long frames are still possible, especially under heavy system load. Report the camera mode, what was opening and whether the action was repeatable.
* An old contact can disagree with the current garrison. Read the date, confidence and source. A convoy reaching the port can still be delayed inland. The 14 strategic sites summarise a world. They do not give every individual settlement or soldier a separate map marker.

## Report a problem

Please use [GitHub Issues](https://github.com/wlord164/Humanity-Scattered/issues). Include the HS version, ORION build, campaign pace, approximate game date and steps to reproduce. For terrain, blocked marches or repeated cargo, add the seed if available, generator version, system, planet, world class, selected site and any order receipt. For a performance problem include approximate fleet size and whether the game was paused. Remove personal information from screenshots and logs. Keep an untouched save locally. Never post the generated game copy.

## Recovery

Close ORION and back up the full Profile and Flight.ini. Keep each version in its own folder. If the installer reports damaged files, verify the published checksum and extract again to a fresh folder. If a version check fails, keep the existing working installation and wait for compatible integration. To roll back, open the original launcher's folder and load its corresponding campaign. The previous stable release remains [available here](https://github.com/wlord164/Humanity-Scattered/releases/tag/v0.3.0).
