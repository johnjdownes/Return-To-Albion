#[compute]
#version 450

layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

layout(set = 0, binding = 0) uniform sampler2D src_tex;
layout(rgba16f, set = 0, binding = 1) uniform restrict writeonly image2D dst_image;

layout(push_constant, std430) uniform Params {
	ivec2 size;
	ivec2 dir;
	float sigma;
	int reach; // How far it looks to either side. Grows with the picture, or the blur would be cut off at high resolutions.
	int pad0;
	int pad1;
} params;

void main() {
	ivec2 coord = ivec2(gl_GlobalInvocationID.xy);
	if (coord.x >= params.size.x || coord.y >= params.size.y) {
		return;
	}

	vec2 inv_size = 1.0 / vec2(params.size);
	vec2 uv = (vec2(coord) + 0.5) * inv_size;
	vec2 axis = vec2(params.dir) * inv_size;
	float falloff = -0.5 / (params.sigma * params.sigma);
	vec4 c = textureLod(src_tex, uv, 0.0);
	float total = 1.0;

	// Two neighbours are read at once, at the point between them where the sampler mixes them by their weights.
	for (int i = 1; i <= params.reach; i += 2) {
		float near = exp(falloff * float(i * i));
		float far = i < params.reach ? exp(falloff * float((i + 1) * (i + 1))) : 0.0;
		float both = near + far;
		if (both < 1e-6) {
			break;
		}
		vec2 o = axis * (float(i) + far / both);
		c += (textureLod(src_tex, uv + o, 0.0) + textureLod(src_tex, uv - o, 0.0)) * both;
		total += 2.0 * both;
	}

	c /= total;
	imageStore(dst_image, coord, c);
}
