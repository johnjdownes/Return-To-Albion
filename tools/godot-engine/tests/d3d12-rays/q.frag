#version 460
#extension GL_EXT_ray_query : require
layout(set = 0, binding = 0) uniform accelerationStructureEXT tlas;
layout(location = 0) out vec4 col;
void main() {
	vec2 uv = gl_FragCoord.xy / 32.0;
	vec3 org = vec3(-1.5 + 6.0 * uv.x, -1.5 + 3.0 * uv.y, 5.0);
	rayQueryEXT q;
	rayQueryInitializeEXT(q, tlas, gl_RayFlagsTerminateOnFirstHitEXT | gl_RayFlagsOpaqueEXT, 0xff, org, 0.0, vec3(0, 0, -1), 100.0);
	rayQueryProceedEXT(q);
	col = vec4(-1.0);
	if (rayQueryGetIntersectionTypeEXT(q, true) != gl_RayQueryCommittedIntersectionNoneEXT)
		col = vec4(rayQueryGetIntersectionTEXT(q, true), float(rayQueryGetIntersectionInstanceCustomIndexEXT(q, true)), 0, 1);
}
