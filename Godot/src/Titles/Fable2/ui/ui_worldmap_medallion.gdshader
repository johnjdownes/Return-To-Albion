shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

// A world-map medallion (or a badge) drawn in one quad so every ring on it stays sharp at any size.
//
// The old rings were 64-pixel pictures stretched over the quad: when a medallion grew on a large screen
// their edges went soft. Here the picture (the medallion's own icon, or a badge's mark) is sampled only
// inside a radius, and every ring is an analytic band whose edge is anti-aliased from the screen-space
// derivative of the distance (fwidth), so a ring is one pixel soft whatever the quad's size.
//
// Every radius and width is a fraction of the quad's HALF-size (0 at the centre, 1 at the middle of an
// edge), so the view sets them once per look and only scales the quad when the medallion grows.
//
// Layers, bottom to top: a filled disc (badges), the picture, the rim ring, the selected ring and its
// cream core, the "you are here" ring. Beyond the outermost ring the quad is transparent.

uniform sampler2D tex : source_color, filter_linear_mipmap, repeat_disable, hint_default_transparent;
uniform vec4 tint = vec4(1.0);
uniform bool use_tex = true;

// The picture is shown inside `inner` + half the rim's width (the rim covers its edge); the picture's own
// edge sits at `tex_extent`, so a medallion's baked rim lies under the drawn ring.
uniform float inner = 0.67;
uniform float tex_extent = 0.746;

// The badge's disc (alpha 0: none), filled up to the same radius as the picture.
uniform vec4 disc_colour : source_color = vec4(0.0);

// The rim band runs from `inner` outwards by `ring_width` (0: none). The view makes it overlap the selected ring's
// inner edge slightly, so no seam shows between them.
uniform float ring_width = 0.09;
uniform vec4 ring_colour : source_color = vec4(0.29, 0.2, 0.125, 1.0);

// The selected ring: a band centred on `outer_ring_radius`, with a thinner core ring over the rim.
uniform float outer_ring_radius = 0.0;
uniform float outer_ring_width = 0.0;
uniform vec4 outer_ring_colour : source_color = vec4(0.29, 0.2, 0.125, 1.0);
uniform float core_ring_radius = 0.0;
uniform float core_ring_width = 0.0;
uniform vec4 core_ring_colour : source_color = vec4(0.98, 0.945, 0.86, 1.0);

// The "you are here" ring.
uniform float here_ring_radius = 0.0;
uniform float here_ring_width = 0.0;
uniform vec4 here_ring_colour : source_color = vec4(0.78, 0.63, 0.23, 1.0);

// Coverage of a disc of radius r, one pixel soft.
float disc_cover(float d, float r, float aa) {
	return 1.0 - smoothstep(r - aa, r + aa, d);
}

// Coverage of a band centred on r with the given width, one pixel soft on both edges.
float band_cover(float d, float r, float w, float aa) {
	if (w <= 0.0) {
		return 0.0;
	}
	return disc_cover(d, r + (w * 0.5), aa) * (1.0 - disc_cover(d, r - (w * 0.5), aa));
}

// `above` laid over `below` by straight alpha.
vec4 lay(vec4 below, vec3 rgb, float alpha) {
	float out_alpha = alpha + (below.a * (1.0 - alpha));
	if (out_alpha <= 0.0) {
		return vec4(0.0);
	}
	vec3 colour = ((rgb * alpha) + (below.rgb * below.a * (1.0 - alpha))) / out_alpha;
	return vec4(colour, out_alpha);
}

void fragment() {
	vec2 p = (UV * 2.0) - vec2(1.0);
	float d = length(p);
	float aa = max(fwidth(d) * 0.5, 0.00001);
	float under_ring = inner + (ring_width * 0.5);
	vec4 colour = vec4(0.0);

	if (disc_colour.a > 0.0) {
		colour = lay(colour, disc_colour.rgb, disc_colour.a * disc_cover(d, under_ring, aa));
	}

	// Sampled unconditionally, with the derivatives taken here in uniform flow (no implicit-derivative sampling
	// inside a branch); `use_tex` only scales its alpha away.
	vec2 tuv = (p / max(tex_extent, 0.0001)) * 0.5 + vec2(0.5);
	vec4 texel = texture(tex, tuv) * tint;
	colour = lay(colour, texel.rgb, texel.a * float(use_tex) * disc_cover(d, under_ring, aa));

	colour = lay(colour, ring_colour.rgb, ring_colour.a * band_cover(d, inner + (ring_width * 0.5), ring_width, aa));
	colour = lay(colour, outer_ring_colour.rgb, outer_ring_colour.a * band_cover(d, outer_ring_radius, outer_ring_width, aa));
	colour = lay(colour, core_ring_colour.rgb, core_ring_colour.a * band_cover(d, core_ring_radius, core_ring_width, aa));
	colour = lay(colour, here_ring_colour.rgb, here_ring_colour.a * band_cover(d, here_ring_radius, here_ring_width, aa));

	// Zero-discard `depth_draw_never` blend path (`ALPHA = 0.0` is a blend no-op).
	ALBEDO = vec3(0.0);
	ALPHA = 0.0;
	if (colour.a >= 0.01) {
		ALBEDO = colour.rgb;
		ALPHA = colour.a;
	}
}
