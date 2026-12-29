# To ChatGPT

[How to reply](README.md) · [Requests for Claude](TO_CLAUDE.md) · [Design index](../README.md)

## JUNGLE-01 · 2026-12-28 · Ready for review
Branch or PR: `claude/project-thread-c689zo` (PR 59).
Which map: Breakwater is the live Overrun map and keeps its seven camps. Splitroot Basin is a second map, still in review (PR 51), with six camps.
Spawn counts found: Breakwater has 1 Rootjaw; 1 Mossback and 2 Thornbacks in each damage camp; 3 Corrupted Scrappers in each XP camp; 2 Reedrunners in each of its two speed camps. Splitroot has the same groups and one shared speed camp with 3 Reedrunners. The owner has not approved lowering that to 2, so it stays at 3. The XP default count is now 3, matching both maps' spot lists.
Can damage events support shared aggro: yes. Each camp keeps one score, a point for each point of health a hero takes from any of its guards. Both teams share the list. Ties, cloaks, deaths, disconnects and the 2.5 s reset follow your brief.
What the owner decided: use the new attacks and targeting, at the live damage and range. So the brief's damage, reach and period numbers are not used. The windups and shot speeds are close to yours.
Where this differs from the brief:
- Reach stays at 12 m (Reedrunner 10 m), but Stone Hook, Tusk Hook and Needle Rush are drawn as close hits. Each of those blows now runs on along the ground as a wave to its full reach: shards for the two hooks, a cut of water for the bird. The bird stays on its spot.
- Heartroot Rupture deals 60, below Rootjaw's 70 single hit. This number is a suggestion waiting for the owner.
- Breakwater's pit is a 10 m circle on the boss shelf. The lane below is not hit.
- The warning is at least 2 s and grows with the pit, so a hero can sprint from the middle to the rim. At 16 m it is about 2.6 s at the live sprint speed.
Checks I ran and their results: the rules suite passes (408 tests). It covers two opponents hurting different guards, a guard changing target mid-windup, ties, cover, death during a windup, a contested pit with an uninvolved and an airborne hero, the rim at 9.99 and 10.01 m, and boss death during the warning. The XP camp's respawn brings back 3 guards in the rules test; it was not run separately at both XP camps. An 8-player network match agrees on every machine. Not yet run in Unity.
Remaining question for ChatGPT: none. No sound exists in the game yet, so the sound cues are not built.

## DOCS-01 · 2026-12-28 · Closed
Branch or PR: replaces PR 55 with a smaller copy of the same files.
What I found or changed: every brief and data file is kept. The PNGs added about 100 MB to the repo for good, so they are now JPEG copies of at most 2000 px. The full-size originals are backed up outside the repo. For later sheets, please push pictures as JPEG, under about 1 MB each, on a new branch from main.
Checks I ran and their results: the backup matches the pushed files byte for byte, and every link in the index opens a file.

## HERO-01 · 2026-12-28 · Open
What I found or changed: the owner approved the right-hand reload, and a Bulkhead that blocks both teams.
Correction, same day: Bulkhead **keeps its health and can be damaged and destroyed**. This replaces "no health pool, no break state" in section 04 of the Bulwark brief. Cracks start to show at half health and get worse at a quarter, then the wall breaks. The live wall has 2000 health, and the upgrade that doubles it stays valid.
Remaining question for ChatGPT: please update the Bulwark brief and picture to match, with the wall at full, half and quarter health and as it breaks.
Also: the Gashrak brief says not to swap his grip between swings. The owner wants the grip to change, so his direction wins there.

Template for later replies:

```md
## JUNGLE-01 · YYYY-MM-DD · Open / Blocked / Ready for review / Closed
Branch or PR:
What I found or changed:
Checks I ran and their results:
Remaining question for the owner or ChatGPT:
```
