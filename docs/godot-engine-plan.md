# Godot engine: what to improve, and what to ray trace next

Written 23 Dec 2026 from the game's code, Godot's source up to its development branch of 22 Dec 2026, and trial builds.
Nothing here is built into the game yet. No speed numbers are given, because nothing could be measured on a real card.

## Part 1: engine version and fixes

| Order | Step | Why | State of the evidence |
|---|---|---|---|
| 1 | Move from Godot 4.7.1 to 4.7.2 | 57 fixes. Among them a render-thread crash we patch ourselves on Android (`0002`) and slowdowns with fast-polling mice on Windows | The game compiles with 0 warnings and passes its tests, apart from failures caused by the test machine. The three Windows patches apply unchanged. The template was not rebuilt; the Android patches were not re-tested as a set |
| 2 | Add fixes to our patched Windows engine | See the list below | All apply cleanly to our tree. Not compiled |
| 3 | Move to Godot 4.8, once 4.8.1 or later is out and the RTX test has passed | Faster calls from the engine into C#, optional sun contact shadows, optional texture streaming | Needs .NET 10. The game compiles after a one-word change (`SettingInfoIcon._MakeCustomTooltip` returns `GodotObject`), with 25 warnings about retired calls. Our patches conflict in at least three engine files. Not run |
| 4 | Take the render thread rewrite from 4.9 | See below | Merged in Dec 2026; too new to ship |

### Fixes worth adding to the patched engine (step 2)

- **Our own C# race fixes from Android: `0004`, `0005`, `0007`, `0008`.** They stop objects being freed twice or mixed
  up when the render thread and garbage collection overlap. The desktop also uses the separate render thread by default
  (`render_thread`), so it has the same faults, only more rarely. `0006` makes duplicating interface items faster.
- **Crashes:** corrupted material list when a material is freed (godotengine/godot#126394); render device left owned by
  a dead thread at exit (#126350); tasks freed after C# has shut down (#125357). `GameExit` works around a crash at exit;
  whether #126350 is its cause is not known.
- **Less work per frame:** moving objects (#126457), sun-shadow culling (#126268), culling threads (#126477), volumetric
  fog without a copy each frame (#126338).

These reach only players of the patched engine. Ordinary packages use Godot's official one.

### Limits the game works around

| Limit | Where we work around it | Fixed upstream? |
|---|---|---|
| The render thread also picks up other jobs, so a simple question to it can wait for a shader compile | `Engine_ServerSyncs` counts the waits | Yes, in 4.9 development (#126599) |
| Bounced light (SDFGI) ignores objects that arrive later, so the game rebuilds all of it | `Engine_GiRefresh` | No. A small patch could refresh only the changed area |
| FSR 2 cannot be told the camera cut | `Engine_TemporalHistoryEffect` | No. Our patch `0003` has it |
| Direct3D 12 has no ray tracing | Our patch `0001` | No (#118654 is open) |
| Swapping a live texture for one of another size can hang Direct3D 12 | `Engine_TexLibrary` skips it | No fix found |
| Reading a mesh back stops the graphics card | `Engine_MdlSurfaceArrays` keeps copies | No fix found |

HDDAGI, Godot's intended replacement for SDFGI, is still an open pull request that changes 82 files (#119869). Wait for it.

## Part 2: ray tracing beyond the sun

### How the game does it today (Modern lighting)

- **Lamps, torches, fires:** each placed lamp has a shadow of the fixed scenery baked in advance. Characters cast live
  shadows from only the nearest 2 lamps by default, 16 at most (`placed_shadow_limit`).
- **Water:** a mirror camera draws the scene a second time, 272 to 576 lines high and as rarely as every fourth frame
  (`Engine_WaterQuality.MirrorFor`). A screen-space search fills in the rest.
- **Metal and polished surfaces:** Fable 2 has no metal maps. A shiny material shows one fixed picture of surroundings,
  weighted by its specular map. The material tells Godot it is fully rough, so no engine reflection can see it.
- **Corner shading:** a screen-space effect (GTAO) plus baked shading. **Bounced light:** SDFGI.

### Two foundations

- **A. A ray scene for everything near the camera.** Today it holds only what the sun needs, so it is empty indoors.
- **B. Surface colour for whatever a ray hits.** Rays currently answer only "blocked or not". Reflections and bounced
  light need the colour, texture and lighting of the thing they hit. This is the larger of the two.

### Features, in the order to build them

| Order | Feature | What you would see | Needs | Size | Main risk |
|---|---|---|---|---|---|
| 1 | Ambient occlusion | Correct soft shading under and between things, without halos or loss at screen edges | A | Small: it can fill the texture the present effect fills | Doubling up with baked shading |
| 2 | Lamp, torch and spell shadows | Every nearby light casts from every character and door, not only two | A | Medium | A lamp's own casing blocks its light; noise from soft shadows |
| 3 | Reflections on armour, weapons, polished and wet surfaces | Real surroundings instead of a fixed picture | A, B, and materials that state their shininess | Large | Changes the original look; needs a denoiser |
| 4 | Water reflections | Rivers, waves and several water levels at once, with things that are off screen | 3, plus a pass of its own because water is see-through | Medium after 3 | Can look worse than the mirror on a flat lake, so keep the mirror there |
| 5 | Bounced light, replacing SDFGI | Light that reacts at once to doors, fires and new objects | A, B | Largest | Shifts the mood of every scene |
| Later | Leaf and fence shadows, lamp light shafts | Finer shadows through foliage and fog | B; 2 | Small to medium | Cost of dense foliage |

**Denoiser:** DLSS Ray Reconstruction fits 3 to 5 and comes with the NVIDIA kit already in use. It needs each pixel's base
colour, reflectivity, normal and roughness, which the game does not output now. Other cards would need another denoiser.

**Not recommended:** full path tracing. The game's baked light and colours are not physical, so it would mean relighting
the game. Light patterns through water (caustics) cost much for little.

## Recommendation

1. Move to 4.7.2 and add the step 2 fixes, then rebuild the patched engine.
2. Build foundation A, ambient occlusion and lamp shadows, off by default.
3. Test on the RTX card, together with DLSS and the sun shadows.
4. Only if those look right and run well: foundation B and reflections, then water.
