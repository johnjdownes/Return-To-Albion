# First person: the plan

Fable II's built-in first person, played the whole way through: walking, fighting, aiming and talking from the
hero's eyes with the body in view. Holding LB (the game's own stand-still look) is unchanged.

Step 1 is built: the controller's hold-Back wheel has a First Person / Third Person wedge, H does the same on the
keyboard, the choice is kept for next time, and the field of view is a setting (Options › Controls › Mouse &
Camera). The view is built in (eye 12 cm in front of the head, head hidden, gun aim over the shoulder). The old bundled
First Person mod is removed: an installed, unedited copy is deleted on the next start; a copy the player edited
is left alone and, while it is switched on, the built-in view steps aside for it. Step 2 is built in part (see its table); steps 3 and 4 are proposals to check before they are built.

## Step 2: no clipping, and the camera stays with the body

Built: the first three rows (marked Done). The neck and weapon rows need a look in the game before anything is changed.
The eye's follow is a setting, Options › Controls › Mouse & Camera › First-Person Body Follow (0 to 100 percent).

| Problem | What players would see | Proposed fix |
|---|---|---|
| The eye follows the game's collision capsule, not the animated head | Rolling, ducking, kneeling, sitting, being knocked down: the body moves and the camera does not, so you look out from inside your chest or float above your body | Done: the drawn camera follows the hero's animated head each frame, smoothed, eased in and out over a quarter second, never above the game's eye, held to 5 cm sideways of it; walking does not bob (soft dead zones of 6 cm vertically and 3 cm sideways) and the eye never drops below 0.6 m above the feet |
| The eye pokes through walls | Pressed against a wall or a door you see through it | Done: the 5 cm sideways limit keeps the eye inside the space the game's own capsule keeps clear of walls (the shell has no collision of its own), and first person draws with a 2 cm near plane instead of 5 cm |
| The hero's own body is treated like any other object | Looking down, the body may flicker, drop to low detail or vanish, because the camera is inside its bounds | Done (checked): the culling test treats a near-plane corner inside the hero's bounds as visible, so the own body stays drawn; no change was needed |
| Hiding the head leaves an open neck | Looking down you see inside the collar, a hood, the back of long hair, a beard or a cape | To check in play, then hide or shrink those parts too (collars, hoods, beards, hair below the neck) for that player's view only; the shadow keeps them |
| Weapons pass close to the eye | Sword and hammer swings and gun barrels cut through the camera | To check in play (the nearer 2 cm plane helps), then hold drawn weapons slightly lower and further out in first person |

## Step 3: combat that matches what you see

Built (to check in play): gun aim, shot direction, the centre dot and the hit marker. Settings, all in Options › Controls ›
Mouse & Camera: First-Person Gun Aim (on: aim from the eyes with a centre crosshair; off: over the shoulder),
First-Person Crosshair (the dot) and First-Person Hit Direction (the arcs). All three default to on.

| Problem | What players would see | Fix |
|---|---|---|
| Aimed shots use a cursor that wanders over the screen | The crosshair drifts away from the centre; turning feels wrong | Done (built; to check in play): aiming a gun stays in first person for the player this machine's mouse and first pad drive. The guest's aim cursor is pinned at the centre, the mouse and the right stick (both axes) turn the view, and the game's own reticule sits at the centre. Over the shoulder is kept for split-screen player two, and when First-Person Gun Aim is off |
| Shots leave from the gun, not the eye | A post right in front of the gun is hit although the crosshair is past it | Done (built; to check in play): the aim's points are aligned along the view's ray each update, so the game's own cast from the centre states the point under the crosshair and the shot goes from the gun to it |
| Melee and quick shots pick the nearest enemy, even off screen | You swing or fire at someone you cannot see | To check in play first: the game's ability probes already search a 45 degree cone either side of the camera's forward, which in first person is the view. Bias only if play shows off-view picks |
| Aimed spells | Same cursor problem as guns | Stay in first person already (magic aim never released the hold); check in play |
| No crosshair when not aiming | Hard to judge what you are facing | Done (built; to check in play): a small centre dot in first person when no aim reticule is up, in each player's own view; the HUD file can hide or scale it (widget FirstPersonCrosshair) |
| Attacks from behind | No way to tell you are being hit from behind | Done (built; to check in play): a red-orange arc on a ring round the centre of the view, towards the attacker, fading over 1.2 seconds (up to four; widget FirstPersonHitMarker). It keeps pointing at where the attacker stood as you turn |

Split screen: player two keeps the over-the-shoulder gun aim for now (the native first-person aim acts only on this
machine's own camera manager); their dot and arcs do work in their half.

## Step 4: transitions and comfort

| Problem | What players would see | Status |
|---|---|---|
| Doors, chests, ladders, finishers, sitting, expressions switch to third person and back | A hard cut out of your eyes and back again | Done (to check in play). Simple actions (chest, pick-up, door knock, switch, read) stay in first person: Options > Controls > Mouse & Camera > Stay in First Person for Simple Actions. Ladders, guild and tomb doors, digging and finishers keep the game's camera: the hold blends (0.35 s) when it returns, and the host blends the picture across a cut into or out of first person (0.4 s): Options > Controls > Mouse & Camera > Smooth First-Person Transitions. While one of the hero's own uses runs the hero is no longer turned to the view (melee is not affected). The keep holds through the use script's own camera on and off, and lets go after 8 s so a use that waits on its own camera still finishes. The hero's head stays hidden while the view glides out of first person (first half of the blend), and stays shown while the camera flies in from far away. Aim flips are not blended. |
| Camera shake was tuned for a camera behind the hero | Hits, explosions and landings shake much harder at the eye | Done (to check in play). Options > Controls > Mouse & Camera > First-Person Camera Shake (default 40 percent of the Camera Shake setting). |
| Turning speed | Motion sickness for some players | Done (to check in play). Options > Controls > Mouse & Camera > First-Person Stick Turn Speed (50 to 200 percent; the right stick, and the gun-aim stick turn; the mouse is unaffected). Head bob: walking does not bob since step 2, and Body Follow 0 percent turns the follow off; field of view is already a setting. |
| "Press A" picks the nearest thing | You open the chest beside you, not the door you look at | Not built: the ability probes already search a 45 degree cone about the camera's forward, which in first person is the view, and the target search has a first-person branch. Bias only if play shows the wrong thing picked. |
| Conversations, expressions, sitting | Kept in first person, facing the speaker (from the mod); check it reads well | Review in play |
| Split screen | The partner should still see your head | Already per view; check in play. `CannedActionCamera.Active` is class-wide, so one player's ladder may drop both players' holds for its length; check in play (Fable 3 uses IsValid(hero); Fable 2's equivalent is unconfirmed). |

## Step 5: spells

Built (to check in play):

- A spell charged in first person while the game holds a target (a targeted cast) is aimed at the enemy nearest the centre of the view (within 10 degrees, kept to 15 for steadiness, in sight, nearer the centre by 3 degrees to switch). The game's own target is replaced only when it is within 45 degrees of the centre and no lock is held. A charge with no target (an area cast) is left alone. Options > Controls > Mouse & Camera > First-Person Spell Aim (`first_person_spell_aim`, on). Native side: `Fable2/src/vfs/src/hooks/fp_spell_aim.cpp`, the hold's flag 2 (`REFII_CAMERA_HOLD_SPELL_AIM`).
- The centre dot shows what the release will do: a segmented ring round the dot with a ring on the enemy (targeted), or the segmented ring at a wider radius with the dot hidden (area). One segment per spell slot in use, the first ones bright for the charge level, the rest faint, a gentle pulse once fully charged.
- Particle effects within about a metre of the eye are thinned, never removed (`first_person_effect_fade`, 0 to 1, default 0.65). Thinned: ordinary, additive, subtractive and darkening particles (`fx_particle*`), the ONE/ONE additive layer (`fx_particle_addone`, where most spell glow lives), the game's spell particles (applied after their alpha test, so none vanish) and spell circles. Distortion (`fx_particle_disp`, `fx_mesh_disp`) is left alone. On a split screen it applies only while both halves are in first person, because one shader global serves both.
- The settings have no in-game settings page rows (like the other first-person settings); they are in the launcher.

To check in play:

- whether the release takes the targeting component's target (the spell hits the ringed enemy);
- whether the game's own target circle follows the pick;
- how the 45 degree rule feels (a stick pushed hard toward an enemy off screen stays the player's choice);
- whether the fade dims the hands' glow too much;
- whether the charge segments match the HUD's spell column;
- online, as a joiner: the aim acts on the joiner's own spell and the ring and release match what the host sees (the hold and the stated words are per player here);
- whether an area cast really reports no target while charging (the ring then shows wide), and that the sight test is not blocked by the enemy's own body.

## How each step is checked

The game cannot run in the cloud build machine, so every step needs a play test on a PC with the game: walk,
roll, sit, climb a ladder, open a door and a chest, fight with sword, gun and spells, talk to someone, and play a
split-screen session. Each step lists what was checked in its notes.

Spells (step 5): charge a targeted spell with an enemy off to one side and release (it hits the ringed enemy), charge an area spell (wide ring, no target ring), hold the lock button on one enemy and charge at another (the lock is kept), push the stick hard toward an off-screen enemy (the game's target is kept), watch the segments fill and pulse when full, cast an area spell and see through its glow at the eye, and repeat on split screen and online. The Manual Test Log rows T-169 to T-182 list these.
