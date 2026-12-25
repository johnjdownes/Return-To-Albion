# Our Godot engine and its ray tracing

Written 23 Dec 2026. The game moved from the official Godot 4.7.1 to our own build of the 4.9 development code.
`tools/godot-engine/README.md` says what is in it, how to build it and what was left out.

**None of it has run on a graphics card yet.** Everything below was checked in software, so nothing is known about speed, and
the pictures have only been seen in small test rooms.

## What the game gets

| | Before | Now |
|---|---|---|
| Lamps, torches, fires, spells | Characters cast live shadows from the nearest 2 by default, 16 at most | Optional traced shadows of people and creatures, by up to 8 lights at once (4 on Low), and of scenery by fires and spells. Fires and spells had none before; they compete for the places with the lamps, and a flame's shadow gets softer with distance |
| Metal, glass, polished and wet surfaces | One fixed picture of surroundings | Optional traced reflections. Metal is known by its texture's name, or its bright, coloured or very bright highlight |
| Water | A second drawing of the scene, plus what is on screen | Optional traced reflections with things that are off screen. The mirror stays where it is off |
| Flames, smoke, spells and glass | Missing from the water's mirror | Drawn into traced reflections on water, metal and glass. Near the camera, a fire behind you lights what mirrors and bounced light see |
| Corners and creases | A screen effect with halos, plus baked shading | Optional traced shading |
| Bounced light | SDFGI | Optional traced light that reacts at once. SDFGI now takes in late geometry without starting over |
| Leaves and fences | Shadow maps | Optional exact sun shadows |
| Lamp light shafts | Blocked by baked shadows of the scenery and rough shapes of people | Optional rays, so whatever stands in a shaft blocks it |
| Camera cuts | FSR 2 kept the last picture, or lost all of the view's lighting to forget it | One call, for every effect that keeps a history |

Everything optional is off by default and falls back to what was there before on a card without ray tracing. The Classic
lighting is unchanged.

## What to look at on a real card

Do the play test in `dlss-plan.md` first, starting with everything off. Then one effect at a time:

| Effect | Look at | Main risk |
|---|---|---|
| All off | Frame time and picture against the last release; loading; an hour of play | A development version of Godot under a whole game |
| Ambient occlusion | Interiors, under furniture | Too dark where shading is baked in as well |
| Lamp shadows | Taverns, caves, a campfire with people round it, a fight with fire spells | The hero's own shadow by a spell in the hand; the shadow of a torch's own bracket; noise |
| Reflections | Armour, swords, wet streets; that wood, cloth and skin do not mirror | Bright painted wood taken for steel; noise when moving |
| Water reflections | Bower Lake, rivers | Worse than the mirror on a flat lake; reflected flames brighter or darker than the flames |
| Bounced light | Doorways, rooms with a fire | Shifts the mood of every scene |
| Leaf shadows, light shafts | Woods at noon; lamps in fog | Cost of dense foliage |

Keep an effect only if it looks better and you would accept its cost.

## Still open

- **See-through surfaces.** Glass and water send their own rays for reflections, and reflections show glass, smoke and spells.
  A fading object and smoke reflect nothing themselves and get no ambient occlusion: the engine finds those per pixel, for
  what is solid behind them. They are short or shapeless, so nothing more is planned.
- **Left out of traced reflections:** the drifting motes of the magic circle (they move on the graphics card alone), effects
  that darken by subtracting, haze (the game's own shaders draw it), and other water (its painted bed shows instead).
- **The sorting of surfaces by name** has never seen the game's own texture names. `surfaces.txt` in the log folder lists what
  it decided and why; wrong words belong in `Engine_SurfaceFinish`.
- **NVIDIA Ray Reconstruction** is built and off by default: NVIDIA's own trained filter in place of ours for all the traced
  effects. It ran only against a stand-in for NVIDIA's library that checks what it is given. Whether the picture is better
  can only be judged on a real card (`dlss-plan.md`, step 13).
- **AMD Frame Generation** works on any card but takes over how the engine shows its pictures, as NVIDIA's does. Worth doing
  once FSR 4 has run on a real card and someone with a Radeon can test it.
- **Android** cannot be exported from this version yet. Its engine patches are moved to 4.9; the export scripts and the
  templates are not, and it needs a phone to test on. `android.md` has the details.
- **No engine release is published**, so the builds on GitHub fail until one is. The `Engine` workflow makes it.
- **Not planned:** full path tracing (the game's baked light and colours are not physical, so it would mean relighting the
  game) and light patterns through water (much cost for little).
- **Waiting for Godot:** its replacement for SDFGI. **No fix known:** changing a live texture's size on Direct3D 12, and reading
  a mesh back without stopping the card. The game works around both.
