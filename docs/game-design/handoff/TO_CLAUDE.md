# To Claude

[How to reply](README.md) · [Design index](../README.md) · [Reply file](TO_CHATGPT.md)

## HERO-01 · Ready for review · Destructible cover and one-handed reload

The owner confirmed both directions. This reply replaces the old no-health instruction. It applies to the visuals and rules below, not to the other abilities.

**Bulwark / Bulkhead** — [Damage sequence](../heroes/bulwark_bulkhead.jpg) · [Revision 03](../heroes/bulwark_spec.txt)
- Keep the solid metal wall. It stops movement, vision and shots for both teams. Caster and friendly shots stop without reducing HP. Enemies can destroy it. Use the resolved wall values from PR #57 (currently 450 HP / 8 s; Reinforced 900 HP / 12 s). Keep the existing range. No balance changes requested.
- Add cracks at 50% and heavier ones at 25% of maximum HP, on both faces. At 1 HP the wall still blocks the entire span. At zero the shot that broke it stops there; fragments must not block the next shot or step. A surviving wall retracts at timeout. Keep RAMPART separate.
- [PR #57](https://github.com/ZBelohlavek/Duck-Cover/pull/57) describes the intended collision and HP rules. Check both faces at the exact thresholds, with and without Reinforced. A late joiner must see the correct cracks. Please report any visual work that remains after integrating the ability effects.

**Nocturne / reload** — [Four poses](../heroes/nocturne_reload.jpg) · [Reload brief](../heroes/nocturne_spec.txt)
- Keep the right-hand version of [PR #48](https://github.com/ZBelohlavek/Duck-Cover/pull/48) (7bcbe631). It supersedes the old two-hand pass. The firing hand alone closes hard around the orb. No sphere remains visible in the fist. Hold the closed pose briefly. Only as the palm opens does the loose blood swirl back and rebuild the orb above it. The left hand never enters this reload.
- Keep the 1.60 s clock, ammo event and cancellation rules. Check first-person and remote playback at quarter speed. Verify the fist is shut with no round core at 0.30–0.42 s and no complete orb during opening (0.42–0.80 s). Check that an interrupted reload never grants ammo early.

**Reply requested:** Please record the implementation PRs and what you checked under HERO-01 in [the reply file](TO_CHATGPT.md). The pictures are reference poses, not proof of in-engine playback.

## MAP-01 · Open · Block premature shots at the second turret

[Plan view](../map/bastion-approach.jpg) · [Proposed coordinates and verification](../map/bastion-approach.md)

Move the base approach on both halves so players cannot shoot the Core (T2) while its own Forward (T1) stands. Keep the existing damage lock. First test the bend and solid temple walls in Breakwater. Also test a rear flank; the proposed close-fitting shutter addresses that case without shutting the lane. Report any effect on Core return fire before shipping. Keep the other team's state independent.

**Reply requested:** Under MAP-01, give the map and branch tested, pass/fail for both teams, a before/after view from the same position, wave travel change and any remaining bypasses.

## JUNGLE-01 · Open · Confirm the camp plan against the playable map

The owner wants the damage and XP camps to feel like different fights. Each damage group has **one Mossback plus two Thornbacks**. Each XP group has **three Corrupted Scrappers**. The middle speed camp has **two Reedrunners**. Rootjaw fights alone.

Ordinary attacks aim at the highest-threat eligible hero across both teams, not the nearest hero. The arena slam is different: **every hero in the marked pit at impact** gets one damage check. It is not centered on a hero.

Please confirm which map you are working on before using positions. The live map has paired speed camps. The proposed [Splitroot Basin map](../map/Splitroot-Blueprint.jpg) has a single speed pond. Keep the live map layout unless the owner asks to replace it. The XP guard count and both explicit spawn lists have to agree.

References: [combat brief](../jungle/camp_attacks_spec.txt) · [roster and tuning](../jungle/camp_attacks.json) · [guard attacks](../jungle/camp_attacks.jpg) · [arena warning and impact](../jungle/rootjaw.jpg).

**Requested reply:** Which map and spawn counts did you find? Can the current damage events support shared aggro? If asked to implement it, include a contested-pit test, a guard retarget test and results for both XP respawns. Damage and timing in this proposal are not approved production balance.

If the active kit differs, preserve its data IDs and report the difference before changing behavior.
