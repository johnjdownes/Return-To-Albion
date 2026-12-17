# First person: the plan

Fable II's built-in first person, played the whole way through: walking, fighting, aiming and talking from the
hero's eyes with the body in view. Holding LB (the game's own stand-still look) is unchanged.

Step 1 is built: the controller's hold-Back wheel has a First Person / Third Person wedge, H does the same on the
keyboard, the choice is kept for next time, and the field of view is a setting (Options › Controls › Mouse &
Camera). The view itself is still the bundled First Person mod's (eye 12 cm in front of the head, head hidden, gun
aim over the shoulder). That mod stays in the Mods list as an example; while it is switched on, the built-in view
steps aside for it. Steps 2 to 4 below are proposals to check before they are built.

## Step 2: no clipping, and the camera stays with the body

| Problem | What players would see | Proposed fix |
|---|---|---|
| The eye follows the game's collision capsule, not the animated head | Rolling, ducking, kneeling, sitting, being knocked down: the body moves and the camera does not, so you look out from inside your chest or float above your body | Put the drawn camera on the hero's animated head bone each frame (the host already poses the skeleton at display rate), smoothed so walking does not bob, with a limit on how far it may drift from the game's eye |
| The eye pokes through walls | Pressed against a wall or a door you see through it | Pull the eye back towards the head when the game's camera collision finds something closer than the eye; draw with a nearer clip plane (about 2 cm instead of 5 cm) in first person |
| The hero's own body is treated like any other object | Looking down, the body may flicker, drop to low detail or vanish, because the camera is inside its bounds | Keep the player's own hero at full detail and never culled while their camera is in first person |
| Hiding the head leaves an open neck | Looking down you see inside the collar, a hood, the back of long hair, a beard or a cape | Hide or shrink those parts too (collars, hoods, beards, hair below the neck) for that player's view only; the shadow keeps them |
| Weapons pass close to the eye | Sword and hammer swings and gun barrels cut through the camera | Hold drawn weapons slightly lower and further out in first person, and keep them in front of the near plane |

## Step 3: combat that matches what you see

| Problem | What players would see | Proposed fix |
|---|---|---|
| Aimed shots use a cursor that wanders over the screen | The crosshair drifts away from the centre; turning feels wrong | Stay in first person while aiming (your choice), crosshair fixed at the centre, the stick or mouse turns the view; shots go along the view. The mouse already aims this way in third person (the host aim), so the same path is extended to first person and the controller |
| Shots leave from the gun, not the eye | A post right in front of the gun is hit although the crosshair is past it | The shot aims from the gun to the point under the crosshair, found along the view |
| Melee and quick shots pick the nearest enemy, even off screen | You swing or fire at someone you cannot see | In first person, the target choice favours enemies in front of the view and near the centre |
| Aimed spells | Same cursor problem as guns | Same fix as aimed shots |
| No crosshair when not aiming | Hard to judge what you are facing | A small centre dot, on by default, with a setting |
| Attacks from behind | No way to tell you are being hit from behind | A short-lived marker at the screen edge pointing to the hit |

## Step 4: transitions and comfort

| Problem | What players would see | Proposed fix |
|---|---|---|
| Doors, chests, ladders, finishers, sitting, expressions switch to third person and back | A hard cut out of your eyes and back again | Blend smoothly out and in (the hold's blend time); keep first person through the simple ones (doors, chests, picking things up) |
| Camera shake was tuned for a camera behind the hero | Hits, explosions and landings shake much harder at the eye | Scale shake down in first person, with a comfort setting |
| Head bob and turning speed | Motion sickness for some players | Comfort settings: head-bob strength, field of view (already a setting) |
| "Press A" picks the nearest thing | You open the chest beside you, not the door you look at | In first person, prefer what is near the centre of the view |
| Conversations | Kept in first person, facing the speaker (from the mod); check it reads well | Review in play |
| Split screen | The partner should still see your head | Already per view; check in play |

## How each step is checked

The game cannot run in the cloud build machine, so every step needs a play test on a PC with the game: walk,
roll, sit, climb a ladder, open a door and a chest, fight with sword, gun and spells, talk to someone, and play a
split-screen session. Each step lists what was checked in its notes.
