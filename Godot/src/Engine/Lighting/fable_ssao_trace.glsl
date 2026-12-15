#[compute]
#version 450

// Dual-scale screen-space horizon GTAO pass (PreOpaque, after Forward+ depth prepass).
// Evaluates both tight contact creases (~0.22m: timber beams, fence bars, stair risers, grass roots,
// shoe/plinth ground contact) and medium architectural creases (~0.95m: alcoves, eaves, room corners)
// directly from the hardware depth buffer, including alpha-scissored depth_prepass_alpha surfaces.

layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

layout(set = 0, binding = 0) uniform sampler2D depth_tex;
layout(r8, set = 0, binding = 1) uniform restrict writeonly image2D raw_ao_image;

layout(set = 0, binding = 2, std140) uniform Params {
	mat4 inv_projection;
	mat4 projection;
	vec4 sizes;       // (trace_w, trace_h, depth_w, depth_h)
	vec4 inv_sizes;   // (1/trace_w, 1/trace_h, 1/depth_w, 1/depth_h)
	vec4 radii;       // (r_tight, r_macro, fade_start, fade_end)
	vec4 tuning;      // (num_dirs, num_steps, slope_bias, intensity)
	vec4 frame;       // (direction rotation, step rotation, 0, 0): 0 unless temporal AA averages frames
} params;

const float PI = 3.14159265359;

// The inverse of every projection a camera builds (perspective, off-axis or jittered frustum,
// orthographic, with the reversed 0..1 depth remap) has only these terms: view x from ndc x and
// depth, y from ndc y and depth, z and w from depth alone. Eight multiply-adds instead of the
// sixteen of a full mat4 product, on the ~50 reconstructions a pixel does; exactly the same result.
// Engine_ScreenSpaceAoEffect.HasSeparableInverse checks the shape and the effect stays off for a
// projection without it.
vec3 reconstruct_view_pos(ivec2 depth_px, float raw_depth) {
	vec2 ndc = (vec2(depth_px) + 0.5) * params.inv_sizes.zw * 2.0 - 1.0;
	mat4 inv = params.inv_projection;
	vec4 view = vec4(
		inv[0].x * ndc.x + inv[2].x * raw_depth + inv[3].x,
		inv[1].y * ndc.y + inv[2].y * raw_depth + inv[3].y,
		inv[2].z * raw_depth + inv[3].z,
		inv[2].w * raw_depth + inv[3].w);
	float safe_w = abs(view.w) > 1e-6 ? view.w : (view.w >= 0.0 ? 1e-6 : -1e-6);
	return view.xyz / safe_w;
}

vec2 spatial_noise(ivec2 px) {
	int bx = px.x & 3;
	int by = px.y & 3;
	int b0 = ((bx & 1) << 1) | (by & 1);
	int b1 = (((bx >> 1) & 1) << 1) | ((by >> 1) & 1);
	int bayer16 = (b0 << 2) | b1;
	float angle = (float(bayer16) + 0.5) * (1.0 / 16.0);
	float jitter = fract(52.9829189 * fract(0.06711056 * float(px.x) + 0.00583715 * float(px.y)));
	return vec2(angle, jitter);
}

// 8x8 workgroup + 2-texel apron for 2nd-order planar normal reconstruction when trace matches depth res.
shared float s_depth[12][12];

void accumulate_direction_step(
	vec2 uv_c,
	vec2 step_uv,
	ivec2 depth_max,
	vec3 p_c,
	vec3 n_v,
	float r_macro_sq,
	float inv_tight,
	float inv_macro,
	float slope_bias,
	inout float max_tight,
	inout float max_macro
) {
	vec2 tap_uv = uv_c + step_uv;
	if (tap_uv.x <= 0.0 || tap_uv.x >= 1.0 || tap_uv.y <= 0.0 || tap_uv.y >= 1.0) {
		return;
	}
	ivec2 tap_px = clamp(ivec2(tap_uv * params.sizes.zw), ivec2(0), depth_max);
	float tap_d = texelFetch(depth_tex, tap_px, 0).r;
	if (tap_d <= 1e-6) {
		return;
	}

	vec3 p_s = reconstruct_view_pos(tap_px, tap_d);
	vec3 delta = p_s - p_c;
	float dist_sq = dot(delta, delta);
	if (dist_sq <= 1e-7 || dist_sq >= r_macro_sq) {
		return;
	}

	float inv_dist = inversesqrt(dist_sq);
	float dist = dist_sq * inv_dist;
	float sin_h = dot(delta, n_v) * inv_dist - slope_bias;
	if (sin_h <= 0.0) {
		return;
	}

	// Thin-occluder thickness rejection: prevents foreground fence bars, characters, or foliage cards
	// from casting wide dark halos onto distant background walls while preserving full 90-deg crease AO.
	float front_jump = max(0.0, p_s.z - p_c.z);
	float allowed_thick = mix(0.28, 1.15, clamp(dist * inv_macro, 0.0, 1.0));
	float excess_thick = max(0.0, front_jump - allowed_thick) * 2.25;
	float thick_w = 1.0 / (1.0 + excess_thick * excess_thick);

	float falloff_tight = max(0.0, 1.0 - dist * inv_tight);
	float falloff_macro = max(0.0, 1.0 - dist * inv_macro);

	float h_tight = sin_h * falloff_tight * thick_w;
	float h_macro = sin_h * falloff_macro * sqrt(falloff_macro) * thick_w;

	max_tight = max(max_tight, h_tight);
	max_macro = max(max_macro, h_macro);
}

void main() {
	ivec2 tp = ivec2(gl_GlobalInvocationID.xy);
	ivec2 trace_size = ivec2(params.sizes.xy);
	ivec2 depth_size = ivec2(params.sizes.zw);
	ivec2 depth_max = max(depth_size - ivec2(1), ivec2(0));
	bool same_res = (trace_size.x == depth_size.x && trace_size.y == depth_size.y);

	if (same_res) {
		ivec2 d_base = ivec2(gl_WorkGroupID.xy) * ivec2(8) - ivec2(2);
		uint lid = gl_LocalInvocationIndex;
		for (uint idx = lid; idx < 144u; idx += 64u) {
			int lx = int(idx % 12u);
			int ly = int(idx / 12u);
			ivec2 gp = clamp(d_base + ivec2(lx, ly), ivec2(0), depth_max);
			s_depth[ly][lx] = texelFetch(depth_tex, gp, 0).r;
		}
		barrier();
	}

	if (tp.x >= trace_size.x || tp.y >= trace_size.y) {
		return;
	}

	vec2 uv_c = (vec2(tp) + 0.5) * params.inv_sizes.xy;
	ivec2 fp = same_res ? tp : clamp(ivec2(uv_c * params.sizes.zw), ivec2(0), depth_max);
	ivec2 lpx = ivec2(gl_LocalInvocationID.xy) + ivec2(2);

	float d_c = same_res ? s_depth[lpx.y][lpx.x] : texelFetch(depth_tex, fp, 0).r;
	if (d_c <= 1e-6) {
		imageStore(raw_ao_image, tp, vec4(1.0, 0.0, 0.0, 0.0));
		return;
	}

	vec3 p_c = reconstruct_view_pos(fp, d_c);
	float lin_z = -p_c.z;
	if (lin_z <= 0.02 || lin_z >= params.radii.w) {
		imageStore(raw_ao_image, tp, vec4(1.0, 0.0, 0.0, 0.0));
		return;
	}

	// Reconstruct crisp face normal using 2nd-order affine raw-depth planarity so grazing eaves,
	// narrow chamfers, and silhouettes never pick across-corner depth jumps or smear normals.
	ivec2 fp_l = max(fp - ivec2(1, 0), ivec2(0));
	ivec2 fp_r = min(fp + ivec2(1, 0), depth_max);
	ivec2 fp_u = max(fp - ivec2(0, 1), ivec2(0));
	ivec2 fp_d = min(fp + ivec2(0, 1), depth_max);

	float d_l;
	float d_r;
	float d_u;
	float d_d;
	float d_l2;
	float d_r2;
	float d_u2;
	float d_d2;
	if (same_res) {
		d_l = s_depth[lpx.y][lpx.x - 1];
		d_r = s_depth[lpx.y][lpx.x + 1];
		d_u = s_depth[lpx.y - 1][lpx.x];
		d_d = s_depth[lpx.y + 1][lpx.x];
		d_l2 = s_depth[lpx.y][lpx.x - 2];
		d_r2 = s_depth[lpx.y][lpx.x + 2];
		d_u2 = s_depth[lpx.y - 2][lpx.x];
		d_d2 = s_depth[lpx.y + 2][lpx.x];
	} else {
		ivec2 fp_l2 = max(fp - ivec2(2, 0), ivec2(0));
		ivec2 fp_r2 = min(fp + ivec2(2, 0), depth_max);
		ivec2 fp_u2 = max(fp - ivec2(0, 2), ivec2(0));
		ivec2 fp_d2 = min(fp + ivec2(0, 2), depth_max);
		d_l = texelFetch(depth_tex, fp_l, 0).r;
		d_r = texelFetch(depth_tex, fp_r, 0).r;
		d_u = texelFetch(depth_tex, fp_u, 0).r;
		d_d = texelFetch(depth_tex, fp_d, 0).r;
		d_l2 = texelFetch(depth_tex, fp_l2, 0).r;
		d_r2 = texelFetch(depth_tex, fp_r2, 0).r;
		d_u2 = texelFetch(depth_tex, fp_u2, 0).r;
		d_d2 = texelFetch(depth_tex, fp_d2, 0).r;
	}

	float err_l = d_l > 1e-6 ? min(abs(d_c - d_l), d_l2 > 1e-6 ? abs((2.0 * d_l - d_l2) - d_c) : 1e9) : 1e9;
	float err_r = d_r > 1e-6 ? min(abs(d_r - d_c), d_r2 > 1e-6 ? abs((2.0 * d_r - d_r2) - d_c) : 1e9) : 1e9;
	float err_u = d_u > 1e-6 ? min(abs(d_c - d_u), d_u2 > 1e-6 ? abs((2.0 * d_u - d_u2) - d_c) : 1e9) : 1e9;
	float err_d = d_d > 1e-6 ? min(abs(d_d - d_c), d_d2 > 1e-6 ? abs((2.0 * d_d - d_d2) - d_c) : 1e9) : 1e9;

	bool use_r = (d_r > 1e-6) && ((d_l <= 1e-6) || err_r < err_l);
	bool use_d = (d_d > 1e-6) && ((d_u <= 1e-6) || err_d < err_u);
	vec3 dp_dx = use_r
		? (reconstruct_view_pos(fp_r, d_r) - p_c)
		: (d_l > 1e-6 ? (p_c - reconstruct_view_pos(fp_l, d_l)) : vec3(1e-4, 0.0, 0.0));
	vec3 dp_dy = use_d
		? (reconstruct_view_pos(fp_d, d_d) - p_c)
		: (d_u > 1e-6 ? (p_c - reconstruct_view_pos(fp_u, d_u)) : vec3(0.0, -1e-4, 0.0));

	vec3 n_raw = cross(dp_dy, dp_dx);
	float n_len_sq = dot(n_raw, n_raw);
	vec3 view_dir = normalize(-p_c);
	vec3 n_v = n_len_sq > 1e-12 ? (n_raw * inversesqrt(n_len_sq)) : view_dir;
	if (dot(n_v, view_dir) < 0.0) {
		n_v = -n_v;
	}

	float r_tight = params.radii.x;
	float r_macro = params.radii.y;
	float r_macro_sq = r_macro * r_macro;
	float inv_tight = 1.0 / max(r_tight, 0.05);
	float inv_macro = 1.0 / max(r_macro, 0.10);

	// Screen-space UV radius corresponding to r_macro at p_c, capped to keep cache locality high when right up against a wall.
	vec2 max_radius_uv = min(
		vec2(abs(params.projection[0].x), abs(params.projection[1].y)) * (r_macro * 0.5 / max(lin_z, 0.02)),
		vec2(0.14, 0.14 * (params.sizes.z * params.inv_sizes.w)));
	vec2 min_step_uv = params.inv_sizes.zw * 1.5;
	if (max(max_radius_uv.x, max_radius_uv.y) <= max(min_step_uv.x, min_step_uv.y)) {
		imageStore(raw_ao_image, tp, vec4(1.0, 0.0, 0.0, 0.0));
		return;
	}

	int num_dirs = clamp(int(params.tuning.x + 0.5), 2, 4);
	int num_steps = clamp(int(params.tuning.y + 0.5), 3, 6);
	float slope_bias = params.tuning.z + min(0.04, lin_z * 0.0008);
	vec2 noise = fract(spatial_noise(tp) + params.frame.xy);

	float sum_tight = 0.0;
	float sum_macro = 0.0;
	float inv_steps = 1.0 / float(num_steps);
	float angle_step = PI / float(num_dirs);
	float phi0 = angle_step * noise.x;
	vec2 dir = vec2(cos(phi0), sin(phi0));
	float c_step = cos(angle_step);
	float s_step = sin(angle_step);

	for (int d = 0; d < num_dirs; ++d) {
		float pos_tight = 0.0;
		float pos_macro = 0.0;
		float neg_tight = 0.0;
		float neg_macro = 0.0;

		for (int s = 0; s < num_steps; ++s) {
			float frac_s = (float(s) + 0.25 + 0.70 * noise.y) * inv_steps;
			// Quadratic step distribution concentrates samples tightly into 90-degree beam/stair/fence joints while reaching r_macro.
			float t = mix(0.06, 1.0, frac_s * frac_s);
			vec2 step_uv = dir * max(max_radius_uv * t, min_step_uv * float(s + 1));

			accumulate_direction_step(uv_c, step_uv, depth_max, p_c, n_v, r_macro_sq, inv_tight, inv_macro, slope_bias, pos_tight, pos_macro);
			accumulate_direction_step(uv_c, -step_uv, depth_max, p_c, n_v, r_macro_sq, inv_tight, inv_macro, slope_bias, neg_tight, neg_macro);
		}

		sum_tight += 0.5 * (pos_tight + neg_tight);
		sum_macro += 0.5 * (pos_macro + neg_macro);
		if (d + 1 < num_dirs) {
			dir = vec2(dir.x * c_step - dir.y * s_step, dir.x * s_step + dir.y * c_step);
		}
	}

	float inv_dirs = 1.0 / float(num_dirs);
	float occ_tight = clamp(sum_tight * inv_dirs * 1.15, 0.0, 0.85);
	float occ_macro = clamp(sum_macro * inv_dirs * 1.05, 0.0, 0.82);

	float vis_tight = 1.0 - occ_tight;
	float vis_macro = 1.0 - occ_macro;
	// Non-crushing horizon union between tight contact and architectural room creases.
	float ao = min(vis_tight, vis_macro) * mix(1.0, max(vis_tight, vis_macro), 0.28);
	ao = clamp(mix(1.0, ao, params.tuning.w), 0.08, 1.0);

	float dist_fade = 1.0 - smoothstep(params.radii.z, params.radii.w, lin_z);
	ao = mix(1.0, ao, dist_fade);

	imageStore(raw_ao_image, tp, vec4(ao, 0.0, 0.0, 0.0));
}
