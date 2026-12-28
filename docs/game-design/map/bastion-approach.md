# Overrun • Protect the second turret with a bend in the road

**MAP-01 · Proposed blockout, not game code** · [Plan view](bastion-approach.jpg) · [Handoff](../handoff/TO_CLAUDE.md)

The first turret is the Forward Bastion (T1). The second is the Core Bastion (T2).
Attackers should be able to fight T1 without seeing or hitting T2 behind it, including from a side angle. After T1 falls they must turn the corner to siege the Core. Mirror the experience at **both** bases; never open both bases when just one Forward falls.

![Existing approach and proposed elbow](bastion-approach.jpg)

## Why a map change

Breakwater on main at `cd4162d8` has an aligned lane, even though the damage gate in `OverrunServer.cs` already rejects hits on a sealed Core. Protection against damage does not stop the ray or hide a target. Retain that server safeguard. Move the approach and its collision, not the whole scene transform. No change to hero range, tower balance, wave counts or the camp roster.

## A first blockout in metres

Start with Breakwater in Overrun. Keep the Bastion centers and relocate the last stretch of lane; the old firing line should hit warm sandstone, not an invisible barrier. Use the existing thick temple masonry, dark rock backing, bright vines along the top only, and paving that curves with the road. Do not count foliage, thin rails, crates or breakable props as blockers.

**Coordinates.** Ground plane, world metres **after** horizontal stretch. In base A let s = world X + 18, d = −world Z − 60. Increasing d moves toward the defending spawn. For A place at (X,Z) = (−18+s,−60−d); build B with the map's mirror helper (−18+s,+60+d). Do not stretch s again. Use the raw metre helper for walls. These are starting values; keep the visibility and movement tests if you tune them.

| Piece | Local (s,d) in metres | Purpose |
| --- | --- | --- |
| T1 / T2 | (0,0) / (0,24) | Preserve the original two fights. |
| Main temple wing | s −24…10, d 13…17 | Solid from floor to at least 6.5 m. Tie the west end into existing terrain, without covering the side gate or stairs. |
| Short return wall | s 10…22, d 2…5 | Same height. Turns the entry so the far-right shoulder cannot become another straight shot. |
| Elbow | Cross at d 9; round the tip at s 15 | 8 m between opposing wall faces. Carve open ground out to s 20 for 10 m around the outside. Smooth and widen these corners as needed for the full formation. |
| Lane mouth | (15,15) | Update both entrance markers, width, walkable tiles, paving, path controls and checks. Keep the second independent jungle exit. |

**Lane centerline, in attacking order** (reverse it for outgoing waves):

```text
(0, -7) → (0, 0) → (5, 7) → (9, 9) → (14, 9) → (15, 12) → (15, 17) → (12, 21) → (7, 23) → (0, 24) → (0, 32)
```

Do not just paint the road. Replace the straight lane segment in the simulation. Retain the original start, middle approach and wave stop logic. Recut the jungle fill and update navigation, the lane leash and projected wave progress through the bend. Move the low cover near the elbow out of the moving formation. Keep defender spawns, the launch pad, stairs, existing west gate, long-jungle door and drop landings. Do not let the new wall create a climb to the spawn roof. Keep the base exits independent even when either one is blocked. Test the shared Flag Rush layout separately; its gate timing is different.

## Two different sightline problems

**Lane shots.** The stone wings are permanent. A shooter in front of the Forward or on the ledge should see the Forward, not the Core. Rays and real projectiles stop on the same face as the visible wall. The tower model, nameplate, aim assist, attack tracers and target feedback must not give away the covered hitbox. HUD objective cards can remain. No new hitscan-only checks.

**A player who slips past T1.** A bend alone cannot hide T2 from someone standing next to it. To satisfy the literal rule from every approach, test a visible, capped temple shutter immediately around the Core, not across the road. Use opaque collision around the complete damageable volume, including the crown, without obstructing the lane or either spawn exit. The amber square in the drawing marks this concept, not a collider size. Fit it to the measured model and preserve its existing solid footprint. No holes at the back, ledge or top; no extra HP. Do not let the closed state put players inside a collider. Do not make a tower shoot out through opaque cover. **Trade-off to playtest:** the closed shutter also limits early Core return fire. If that changes intended defense, report it before shipping; do not silently give one-way fire or substitute a damage-only lock.

**When its own Forward falls.** Drive the local shutter from that Core’s existing sealed state on the authoritative transition. Remove its sight and projectile block exactly when the Core unlocks. Decorative moving panels must not block an already-open shot or retrospectively pass a projectile. Show the exposed crystal, not a vulnerable icon on a closed door. Keep existing proximity, shield and damage checks and the side gate. The permanent bend stays; a valid shot opens from inside the new court. Replicate correct team state to remote players, replays and late joins. Restore at round reset.

## Checks before approval

| Case | Expected result |
| --- | --- |
| Both T1s standing | Each T1 can be engaged. No direct shot can hit either T2. Test shooter positions across the lane, crouch, jump, ledge, ledge stairs, both jungle routes, side gates, launch arcs, a dash behind T1, a shot from inside the plaza and extreme FoV. Test legal skill and projectile origins, not just the camera. |
| T1 A falls, B intact, then reverse | Only A exposes T2. Solid stone still intercepts the old line. A shot from the open court reaches A's T2 when normal targeting permits. The other base remains covered. Run both-down and reset too. |
| Geometry and targeting | Sample actual collider center, both edges, foot and apex. Sweep hitscan, bolts, splash, arcing throws, pierce and indirect target locks. Closed hits must impact cover, not grant a hit marker, mark, aggro or splash through it. No new damage immunity after unlock. |
| Movement | Spawn four heroes and both waves; send a tank, three abreast, a siege unit and a full wave through each base. No wall cutting or corner stalls. Check the two entrances separately, defender travel times, offsets, leash, drops, side-route access and large unit radii. Report the added seconds per side. |
| Evidence | Run map validation, map/wave/Overrun tests and server collision checks. In Unity capture each team's front, jungle and rear-flank view with T1 alive, then the same court shot after it falls. Test host and remote. Verify no Flag Rush regression. |

**Plan check, not engine verification.** I sampled 952,512 straight 2D segments on both halves. Origins s = −25…22.5 and d = −20…0; targets s = −2.5…2.5 and d = 21.5…26.5, all at 0.5 m steps. 0 missed both proposed wing footprints. Also sampled 1,187 route points (≤0.05 m intervals, including shared endpoints); nearest centerline distance to a proposed wing was 4.0 m. This checks only these two rectangles and one point path, not height, steps, side entrants beyond T1, rig scale, all minion offsets, line of fire in Unity or the closed shutter.

**Other arena.** Splitroot Basin in PR #51 is separate from the default map. Its proposed A Forward is (−5,−37) and Core (0,−73); wave launch is around z = −62. Test this design there if that branch ships. Bend the 18 m road around the base approach, avoiding the side gate, temple entry and wave origin. Refit obstacles and wave inset in that map's coordinates; do not copy the 24 m spacing, overwrite the original JSON or install another lane.
