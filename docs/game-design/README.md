# Duck And Cover | Game design handoff

[Shared notes](handoff/README.md) · [To Claude](handoff/TO_CLAUDE.md) · [To ChatGPT](handoff/TO_CHATGPT.md)

Start with the **brief** for the task, then open the linked PNG for composition and motion cues. Read the matching JSON where available. PNGs are design references, not runtime textures. This directory is outside Unity’s Assets tree on purpose.

## Working in this project

1. Read [the project instructions](../../CLAUDE.md) and check the current hero data, input bindings and rules before implementing anything. Choose one requested feature. These documents do not ask you to apply every brief at once.
2. Use the latest explicit revision first, then the task’s written spec, then the picture. Where an illustration disagrees with a coordinate, use the spec. Keep existing IDs, network ownership, controls and live balance unless the owner explicitly requests a change. Distinguish a mockup’s example values from production rules.
3. For a HUD change read the common visor, then the reticle entry, then the hero. The sheets use a logical 1920 × 1080 viewport with a bottom-left origin. Reticles are relative to screen center with positive Y up. Full-sheet dimensions are for inspection, not runtime positions.
4. Most hero briefs have delimited JSON for icons and reticles. Parse those blocks rather than reading geometry from pixels. Use either the aggregate reticle data or its matching embedded data once, never both. Keep shared hit feedback separate from the base reticle.
5. On game-code tasks, run the relevant checks in the root instructions. Do not treat the PNGs or this reference pack as a passing Unity test.

## Common HUD and sights

| Work | Read | View | Data |
| --- | --- | --- | --- |
| Shared visor | [HUD brief](hud/hud_spec.txt) | [Lancer in play](hud/hud_lancer.jpg) · [State strip](hud/hud_states.jpg) | Embedded icon and sight data |
| Eight reticles | [Reticle brief](hud/reticles_spec.txt) | [Shape and state sheet](hud/reticles.jpg) | [Reticle definitions](hud/reticles.json) |

## Hero kits

The pictures here are reduced JPEG copies, at most 2000 px wide. Where a brief names a `.png`, open the `.jpg` of the same name; pixel crops in the briefs refer to the 6400 × 4000 original, which the owner keeps outside the repo. Use the written hex colors, not colors sampled from the palette. The reload detail is a separate sheet.

Use the data ID rather than guessing a resource filename from the displayed name. Each row covers standard view, aiming, three ability slots and their first-person feedback.

| Hero | Hero data in Resources | Read | View |
| --- | --- | --- | --- |
| Lancer | [lancer.json](../../Assets/DuckAndCover/Data/Resources/Heroes/lancer.json) | [Lancer brief](heroes/lancer_spec.txt) | [Kit](heroes/lancer.jpg) |
| Bulwark | [bulwark.json](../../Assets/DuckAndCover/Data/Resources/Heroes/bulwark.json) | [Bulwark brief](heroes/bulwark_spec.txt) | [Kit](heroes/bulwark.jpg) · [Wall damage](heroes/bulwark_bulkhead.jpg) |
| Mender | [mender.json](../../Assets/DuckAndCover/Data/Resources/Heroes/mender.json) | [Mender brief](heroes/mender_spec.txt) | [Kit](heroes/mender.jpg) |
| Rigger | [rigger.json](../../Assets/DuckAndCover/Data/Resources/Heroes/rigger.json) | [Rigger brief](heroes/rigger_spec.txt) | [Kit](heroes/rigger.jpg) |
| Gashrak | [warchief.json](../../Assets/DuckAndCover/Data/Resources/Heroes/warchief.json) | [Gashrak brief](heroes/gashrak_spec.txt) | [Kit](heroes/gashrak.jpg) |
| Skulk | [skulk.json](../../Assets/DuckAndCover/Data/Resources/Heroes/skulk.json) | [Skulk brief](heroes/skulk_spec.txt) | [Kit](heroes/skulk.jpg) |
| Bolete | [bolete.json](../../Assets/DuckAndCover/Data/Resources/Heroes/bolete.json) | [Bolete brief](heroes/bolete_spec.txt) | [Kit](heroes/bolete.jpg) |
| Nocturne | [vampire.json](../../Assets/DuckAndCover/Data/Resources/Heroes/vampire.json) | [Nocturne brief](heroes/nocturne_spec.txt) | [Kit](heroes/nocturne.jpg) · [Reload sequence](heroes/nocturne_reload.jpg) |

**Bulwark — Bulkhead, revision 03.** This wall blocks movement, sight and shots for both teams. Only enemies can damage it. Cracks appear at 50% and 25% HP, but the wall stays solid until it breaks at zero or retracts on timeout. See the [damage sequence](heroes/bulwark_bulkhead.jpg). The held RAMPART is separate.

**Nocturne — reload, revision 03.** His right hand alone crushes the blood orb. No round core remains inside the closed fist. The palm reopens before the suspended blood spirals back into a sphere. The close-up and revised text replace the two-hand reload.

## Base approaches | Overrun

[Turret sightline plan](map/bastion-approach.jpg) · [Layout and checks](map/bastion-approach.md) — move the road behind the first tower on each side. This is a proposal, not live collision.

## Jungle combat

- [Claude camp brief](jungle/camp_attacks_spec.txt) · [Attack and spawn data](jungle/camp_attacks.json)
- [Four guard attacks](jungle/camp_attacks.jpg) · [Rootjaw: basic, warning and pit strike](jungle/rootjaw.jpg)

Each camp chooses the eligible hero with the most threat across both teams. Guards commit when their warning begins. The boss’s pit strike is the exception: it samples the entire marked arena at impact and hits each hero inside once. Its damage and timings are proposals.

| Camp | Spawn **per camp** |
| --- | --- |
| Speed | 2 × Reedrunner |
| Damage | 1 × Mossback and 2 × Thornback |
| XP | 3 × Corrupted Scrapper |
| Boss | 1 × Rootjaw |

The live **Breakwater** map has seven camps. Its two XP packs currently use two explicit positions each. For three guards, update both the guard count and the position lists. Do not spawn an additional group on top of an existing one. Preserve the map, camp capture and rewards when changing attacks only.

## Splitroot Basin | proposed arena

[Layout brief](map/Splitroot-Claude.txt) · [Layout JSON v2](map/Splitroot.json) · [Updated blueprint](map/Splitroot-Blueprint.jpg) · [Environment concept](map/Splitroot-Basin.jpg)

One shared lane, jungle on both sides. The six-camp concept uses one central speed pack, two damage packs, two XP packs and one boss (15 creatures). Its positions are **not** Breakwater coordinates. The v2 blueprint and layout JSON define the roster; the painting is for materials and atmosphere. Match the map's camps to the attack file by camp ID. Never instantiate both lists.
