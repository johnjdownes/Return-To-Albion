extends RefCounted
static func run(t) -> void:
	var head := "#version 460\n#extension GL_EXT_ray_tracing : require\nlayout(set = 0, binding = 0) uniform accelerationStructureEXT tlas;\nlayout(set = 0, binding = 1, std430) buffer Out { float v[]; } o;\n"
	var tr := "traceRayEXT(tlas, 0, 255, 0, 0, 0, vec3(0), 0.0, vec3(0, 0, -1), 100.0, 0);"
	var v := {
		"empty": head + "void main() {}",
		"store": head + "void main() { o.v[gl_LaunchIDEXT.x] = float(gl_LaunchSizeEXT.x); }",
		"trace vec4": head + "layout(location = 0) rayPayloadEXT vec4 p;\nvoid main() { p = vec4(1); " + tr + " o.v[0] = p.x; }",
		"trace struct": head + "struct P { vec4 a; float b; };\nlayout(location = 0) rayPayloadEXT P p;\nvoid main() { p.a = vec4(1); p.b = 2.0; " + tr + " o.v[0] = p.b; }",
		"push": head + "layout(push_constant) uniform PC { vec4 a; } pc;\nvoid main() { o.v[0] = pc.a.x; }",
		"spec": head + "layout(constant_id = 0) const float sc = 1.0;\nvoid main() { o.v[0] = sc; }",
	}
	v["textures"] = head + "layout(set = 0, binding = 2) uniform sampler2D a;\nlayout(set = 0, binding = 3) uniform sampler2D unused;\nlayout(set = 0, binding = 4, rgba8) uniform writeonly image2D i;\nlayout(set = 0, binding = 5, std140) uniform U { vec4 c; } u;\nlayout(set = 0, binding = 6, std140) uniform W { vec4 c; } unused_ubo;\nvoid main() { imageStore(i, ivec2(gl_LaunchIDEXT.xy), textureLod(a, vec2(0.5), 0.0) * u.c); }"
	for k in v:
		t.check("raygen variant: " + k, t.compile({RenderingDevice.SHADER_STAGE_RAYGEN: v[k]}).is_valid())
	var h2 := "#version 460\n#extension GL_EXT_ray_tracing : require\n"
	var pl := "layout(location = 0) rayPayloadInEXT vec4 p;\n"
	var ps := "struct P { vec4 a; float b; };\nlayout(location = 0) rayPayloadInEXT P p;\n"
	var at := "hitAttributeEXT vec2 bary;\n"
	var ah := {
		"empty": "void main() {}",
		"empty + payload": pl + "void main() {}",
		"empty + payload struct + attrib": ps + at + "void main() {}",
		"attrib only": at + "void main() {}",
		"write payload": pl + at + "void main() { p = vec4(bary, 0, 1); }",
		"write payload struct": ps + at + "void main() { p.a = vec4(bary, 0, 1); p.b = 3.0; }",
		"instance index": pl + "void main() { p.x = float(gl_InstanceCustomIndexEXT); }",
	}
	for k in ah:
		t.check("anyhit variant: " + k, t.compile({RenderingDevice.SHADER_STAGE_ANY_HIT: h2 + ah[k]}).is_valid())
		t.check("closesthit variant: " + k, t.compile({RenderingDevice.SHADER_STAGE_CLOSEST_HIT: h2 + ah[k]}).is_valid())
	var ig := {
		"ignore": pl + at + "void main() { ignoreIntersectionEXT; }",
		"ignore if": pl + at + "void main() { if (gl_InstanceCustomIndexEXT == 7) { ignoreIntersectionEXT; } }",
		"ignore if else store": pl + at + "void main() { if (gl_InstanceCustomIndexEXT == 7) { ignoreIntersectionEXT; } p.x = 1.0; }",
		"terminate if": pl + at + "void main() { if (gl_InstanceCustomIndexEXT == 7) { terminateRayEXT; } }",
	}
	for k in ig:
		t.check("anyhit variant: " + k, t.compile({RenderingDevice.SHADER_STAGE_ANY_HIT: h2 + ig[k]}).is_valid())
	# Every variant in a pipeline of its own, which makes the driver hand it to Direct3D.
	var ps_ := func(code: Dictionary) -> RDPipelineShader:
		var r := RDPipelineShader.new()
		r.shader = t.compile(code)
		return r
	var miss := h2 + "void main() {}"
	for k in v:
		if k != "push":
			t.check("pipeline with raygen: " + k, t.rd.raytracing_pipeline_create([ps_.call({RenderingDevice.SHADER_STAGE_RAYGEN: v[k]})], [ps_.call({RenderingDevice.SHADER_STAGE_MISS: miss})], [], 1).is_valid())
	var gen: String = v["trace vec4"]
	var groups: Array[RDHitGroup] = []
	for k in ah:
		var g := RDHitGroup.new()
		g.closest_hit_shader = ps_.call({RenderingDevice.SHADER_STAGE_CLOSEST_HIT: h2 + ah[k]})
		g.any_hit_shader = ps_.call({RenderingDevice.SHADER_STAGE_ANY_HIT: h2 + ah[k]})
		groups.append(g)
	for k in ig:
		var g := RDHitGroup.new()
		g.any_hit_shader = ps_.call({RenderingDevice.SHADER_STAGE_ANY_HIT: h2 + ig[k]})
		groups.append(g)
	t.check("pipeline with every hit variant", t.rd.raytracing_pipeline_create([ps_.call({RenderingDevice.SHADER_STAGE_RAYGEN: gen})], [ps_.call({RenderingDevice.SHADER_STAGE_MISS: miss})], groups, 1).is_valid())
