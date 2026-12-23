#[compute]
#version 460
#extension GL_EXT_ray_query : enable

// The same with rays from the air to each lamp in place of the baked shadows and the character capsules, so shafts
// follow doors, props and people as they are now. Only built when ray tracing is on (Engine_Rtx).

#define SHAFT_RAYS
#include "fable_postfx_volumetric_shafts.glslinc"
