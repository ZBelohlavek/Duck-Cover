# Ability preview

Films every hero ability without Unity. It plays short scenes through the real rules (`Scripts/Core` on a
loopback session) and draws them with the game's own effect code (`Scripts/Game/AbilityView.cs` and
`Scripts/Game/Abilities`), compiled against a small stand-in for the Unity API (`MiniUnity.cs`). The meshes
it makes each frame are saved and drawn by three.js in a headless browser.

What it doesn't show: Unity's lighting, the map, the HUD, or the hero bodies as they are in the game (it uses
the Blender models). It is for judging shapes, colours, sizes and timing; a real Unity capture still decides.

```
dotnet run -c Release -- <clips folder> [clip or hero ids]           # writes one .json and .bin per clip
node film.js <clips folder> <pictures folder> <heroes folder> <three folder> <clip,clip|all> [every n-th | t=0.2,0.5]
ffmpeg -framerate 30 -i <pictures folder>/<clip>/%04d.jpg -pix_fmt yuv420p clip.mp4
```

- `<heroes folder>` holds `<hero>.glb` files with their clips (made from the project's `art/` models);
  `<three folder>` is the `three` npm package. `film.js` needs Playwright.
- The scenes are in `Clips.cs`: who stands where, who casts, and from whose side it is seen. `_foe` clips are
  seen by the enemy, `_own` clips through the caster's eyes. Each starts 0.4 s before the key press
  (a `hold` clip: before the key goes down; the throw is still at 0).
- `-p:Before=<folder>` builds against another `AbilityView.cs` from that folder, to film before and after.
