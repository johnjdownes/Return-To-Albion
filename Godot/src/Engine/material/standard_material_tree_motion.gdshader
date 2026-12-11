shader_type spatial;
// A TREE under temporal AA (TAA or FSR 2): standard_material_tree.gdshader plus motion vectors for
// the sway. It reads TIME, so Godot counts it as animated and a lamp whose map holds it redraws
// that map every frame; Engine_TreeMotion hands it out only while temporal AA is on, and a shadow
// proxy that keeps one of its surfaces casts with the static tree shader instead (Engine_ShadowProxy).
render_mode blend_mix, depth_draw_opaque, cull_disabled;

#define FABLE_TREE_WIND
#define FABLE_TREE_MOTION
#include "res://src/Engine/material/standard_material_body.gdshaderinc"
