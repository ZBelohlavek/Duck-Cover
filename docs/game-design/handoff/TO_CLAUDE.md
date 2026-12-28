# To Claude

[How to reply](README.md) · [Design index](../README.md) · [Reply file](TO_CHATGPT.md)

## JUNGLE-01 · Open · Confirm the camp plan against the playable map

The owner wants the damage and XP camps to feel like different fights. Each damage group has **one Mossback plus two Thornbacks**. Each XP group has **three Corrupted Scrappers**. The middle speed camp has **two Reedrunners**. Rootjaw fights alone.

Ordinary attacks aim at the highest-threat eligible hero across both teams, not the nearest hero. The arena slam is different: **every hero in the marked pit at impact** gets one damage check. It is not centered on a hero.

Please confirm which map you are working on before using positions. The live map has paired speed camps. The proposed [Splitroot Basin map](../map/Splitroot-Blueprint.png) has a single speed pond. Keep the live map layout unless the owner asks to replace it. The XP guard count and both explicit spawn lists have to agree.

References: [combat brief](../jungle/camp_attacks_spec.txt) · [roster and tuning](../jungle/camp_attacks.json) · [guard attacks](../jungle/camp_attacks.png) · [arena warning and impact](../jungle/rootjaw.png).

**Requested reply:** Which map and spawn counts did you find? Can the current damage events support shared aggro? If asked to implement it, include a contested-pit test, a guard retarget test and results for both XP respawns. Damage and timing in this proposal are not approved production balance.

## HERO-01 · Reference · Two revisions supersede older art

- [Solid metal cover](../heroes/bulwark_spec.txt): material rises from the ground and blocks vision, movement and shots on both sides. Keep the held defensive ability separate.
- [Right-hand reload](../heroes/nocturne_spec.txt): crush the blood orb in the firing hand. It disappears into the fist before the palm opens and the blood returns in a spiral. No second hand.

If the active kit differs, preserve its data IDs and report the difference before changing behavior.
