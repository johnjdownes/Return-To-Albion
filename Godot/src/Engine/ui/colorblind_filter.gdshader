shader_type canvas_item;
render_mode unshaded, blend_disabled;

// The colour-blind correction (Engine_Accessibility.ColorblindMatrix), over the whole screen: a 3x3
// matrix in linear RGB, by rows. Without HDR 2D the screen holds sRGB-encoded values, which are
// decoded first and encoded again after.
uniform sampler2D screen_texture : hint_screen_texture, filter_nearest;
uniform vec3 row0 = vec3(1.0, 0.0, 0.0);
uniform vec3 row1 = vec3(0.0, 1.0, 0.0);
uniform vec3 row2 = vec3(0.0, 0.0, 1.0);
uniform bool linear_input = false;

vec3 to_linear(vec3 c) {
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c));
}

vec3 to_srgb(vec3 c) {
	return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(vec3(0.0031308), c));
}

void fragment() {
	vec4 screen = textureLod(screen_texture, SCREEN_UV, 0.0);
	vec3 c = linear_input ? screen.rgb : to_linear(clamp(screen.rgb, 0.0, 1.0));
	vec3 corrected = max(vec3(dot(row0, c), dot(row1, c), dot(row2, c)), vec3(0.0));
	// The correction never pushes a channel past paper white (or past the source, for HDR highlights).
	corrected = min(corrected, max(c, vec3(1.0)));
	COLOR = vec4(linear_input ? corrected : to_srgb(clamp(corrected, 0.0, 1.0)), 1.0);
}
