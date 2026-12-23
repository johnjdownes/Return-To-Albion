extends Node
# Ray tracing checks for the D3D12 driver. Everything is compared with values worked out on the CPU.
const N := 32
var rd: RenderingDevice
var fails := 0
var checks := 0
var rg: RID
var pipe: RID
var sbt: RID
var r0 := 0
var r1 := 0
var tris := PackedVector3Array([Vector3(-1, -1, 0), Vector3(1, -1, 0), Vector3(-1, 1, 0)])

func check(name: String, ok: bool, info = "") -> void:
	checks += 1
	if not ok:
		fails += 1
	print(("PASS " if ok else "FAIL ") + name + ("" if ok else "  " + str(info)))

func compile(stages: Dictionary) -> RID:
	var src := RDShaderSource.new()
	src.language = RenderingDevice.SHADER_LANGUAGE_GLSL
	for s in stages:
		src.set_stage_source(s, stages[s])
	var spirv := rd.shader_compile_spirv_from_source(src, false)
	for s in stages:
		var e := spirv.get_stage_compile_error(s)
		if e != "":
			print("COMPILE ERROR ", s, " ", e)
	return rd.shader_create_from_spirv(spirv)

func uni(type: int, binding: int, rid: RID) -> RDUniform:
	var u := RDUniform.new()
	u.uniform_type = type
	u.binding = binding
	u.add_id(rid)
	return u

func inst(blas: RID, x: Vector3, id: int, mask := 0xff, sbt := -1, flags := 0) -> RDAccelerationStructureInstance:
	var i := RDAccelerationStructureInstance.new()
	i.blas = blas
	i.transform = Transform3D(Basis(), x)
	i.id = id
	i.mask = mask
	i.hit_sbt_range = r0 if sbt < 0 else sbt
	i.flags = flags
	return i

func make_blas(opaque: bool, indexed: bool) -> RID:
	var bits := RenderingDevice.BUFFER_CREATION_ACCELERATION_STRUCTURE_BUILD_INPUT_READ_ONLY_BIT
	var bytes := tris.to_byte_array()
	var g := RDAccelerationStructureGeometry.new()
	g.flags = RenderingDevice.ACCELERATION_STRUCTURE_GEOMETRY_OPAQUE_BIT if opaque else 0
	g.vertex_buffer = rd.vertex_buffer_create(bytes.size(), bytes, bits)
	g.vertex_count = 3
	g.vertex_stride = 12
	g.vertex_format = RenderingDevice.DATA_FORMAT_R32G32B32_SFLOAT
	if indexed:
		var idx := PackedInt32Array([0, 1, 2]).to_byte_array()
		g.index_buffer = rd.index_buffer_create(3, RenderingDevice.INDEX_BUFFER_FORMAT_UINT32, idx, false, bits)
		g.index_count = 3
	var b := rd.blas_create([g], RenderingDevice.ACCELERATION_STRUCTURE_PREFER_FAST_TRACE_BIT)
	return b

func push(vals: Array) -> PackedByteArray:
	var f := PackedFloat32Array(vals)
	while f.size() % 4 != 0:
		f.append(0)
	return f.to_byte_array()

func file(n: String) -> String:
	return FileAccess.get_file_as_string("res://" + n)

# What a ray at grid cell (x, y) hits: instances at (0,0,z0) id 7 and (3,0,z1) id 42; rays go to -Z from z=5 over x in [-1.5, 4.5].
func expected(x: int, y: int, z0: float, z1: float) -> Array:
	var ox := -1.5 + 6.0 * (x + 0.5) / N
	var oy := -1.5 + 3.0 * (y + 0.5) / N
	for k in 2:
		var lx := ox - 3.0 * k
		if lx > -1 and oy > -1 and (lx + oy) < 0:
			return [5.0 - (z0 if k == 0 else z1), [7, 42][k], k, (lx + 1) / 2, (oy + 1) / 2]
	return []

func compare(name: String, data: PackedByteArray, z0: float, z1: float) -> void:
	var f := data.to_float32_array()
	var bad := 0
	var hits := 0
	var first := ""
	for y in N:
		for x in N:
			var o := (y * N + x) * 8
			var e := expected(x, y, z0, z1)
			var ok: bool
			if e.is_empty():
				ok = f[o] < 0
			else:
				hits += 1
				ok = absf(f[o] - e[0]) < 1e-3 and int(f[o + 1]) == e[1] and int(f[o + 2]) == e[2] and absf(f[o + 3] - e[3]) < 1e-3 and absf(f[o + 4] - e[4]) < 1e-3
			if not ok:
				bad += 1
				if first == "":
					first = "at %d,%d expected %s got %s" % [x, y, e, f.slice(o, o + 8)]
	check(name + " (%d hits)" % hits, bad == 0 and hits > 50, "%d wrong; %s" % [bad, first])

func _ready() -> void:
	rd = RenderingServer.get_rendering_device() if OS.get_cmdline_user_args().has("global") else RenderingServer.create_local_rendering_device()
	print("DEVICE ", rd.get_device_name(), " | ", RenderingServer.get_current_rendering_driver_name())
	check("ray query reported", rd.has_feature(RenderingDevice.SUPPORTS_RAY_QUERY))
	check("ray tracing pipeline reported", rd.has_feature(RenderingDevice.SUPPORTS_RAYTRACING_PIPELINE))
	var ST := RenderingDevice.UNIFORM_TYPE_STORAGE_BUFFER
	var AS := RenderingDevice.UNIFORM_TYPE_ACCELERATION_STRUCTURE
	load("res://variants.gd").run(self)
	make_pipeline()
	var blas := make_blas(true, true)
	var blas_n := make_blas(false, false)
	check("blas build", rd.blas_build(blas) == OK and rd.blas_build(blas_n) == OK)
	var tlas := rd.tlas_create(4, 0)
	check("tlas build", rd.tlas_build(tlas, [inst(blas, Vector3(0, 0, 0), 7), inst(blas, Vector3(3, 0, 1), 42)]) == OK)

	# 1. Ray queries in a compute shader, with push constants.
	var cs := compile({RenderingDevice.SHADER_STAGE_COMPUTE: file("query.comp")})
	var out := rd.storage_buffer_create(N * N * 32)
	var cset := rd.uniform_set_create([uni(AS, 0, tlas), uni(ST, 1, out)], cs, 0)
	var cp := rd.compute_pipeline_create(cs)
	var run_cs := func(mask: float, mode: float):
		var cl := rd.compute_list_begin()
		rd.compute_list_bind_compute_pipeline(cl, cp)
		rd.compute_list_bind_uniform_set(cl, cset, 0)
		rd.compute_list_set_push_constant(cl, push([5.0, mask, mode, 0]), 16)
		rd.compute_list_dispatch(cl, N / 8, N / 8, 1)
		rd.compute_list_end()
	run_cs.call(255.0, 0.0)
	compare("compute ray query", rd.buffer_get_data(out), 0, 1)

	# 2. Move the instances and trace straight after the rebuild, several times in one submission.
	for i in 3:
		rd.tlas_build(tlas, [inst(blas, Vector3(0, 0, i * 0.5), 7), inst(blas, Vector3(3, 0, 2 - i), 42)])
		run_cs.call(255.0, 0.0)
	compare("compute ray query after rebuilds", rd.buffer_get_data(out), 1.0, 0.0)

	# 3. Non-opaque geometry goes through the candidate path, and is confirmed by the shader by instance id.
	rd.tlas_build(tlas, [inst(blas_n, Vector3(0, 0, 0), 7), inst(blas_n, Vector3(3, 0, 1), 42)])
	run_cs.call(255.0, 1.0)
	compare("candidate path, all confirmed", rd.buffer_get_data(out), 0, 1)
	run_cs.call(255.0, 2.0)
	var f := rd.buffer_get_data(out).to_float32_array()
	var ids := {}
	for i in N * N:
		if f[i * 8] >= 0:
			ids[int(f[i * 8 + 1])] = true
	check("candidate path, only id 42 confirmed", ids.keys() == [42], ids.keys())

	# 4. Ray tracing pipeline: raygen, miss, closest hit, any hit, push and specialization constants.
	rt(tlas, blas, blas_n)
	# 5. Ray queries in a fragment shader, straight after a build.
	raster(tlas, blas)

	extras(blas)

	if rd != RenderingServer.get_rendering_device():
		rd.submit()
		rd.sync()
	print("RESULT %d checks, %d failed" % [checks, fails])
	get_tree().quit(1 if fails else 0)

func make_pipeline() -> void:
	rg = compile({RenderingDevice.SHADER_STAGE_RAYGEN: file("trace.rgen"), RenderingDevice.SHADER_STAGE_MISS: file("trace.rmiss"), RenderingDevice.SHADER_STAGE_CLOSEST_HIT: file("trace.rchit"), RenderingDevice.SHADER_STAGE_ANY_HIT: file("trace.rahit")})
	var ms := rg
	var ch := rg
	check("ray tracing shaders created", rg.is_valid())
	var mk := func(s: RID, sc := -1.0) -> RDPipelineShader:
		var p := RDPipelineShader.new()
		p.shader = s
		if sc >= 0:
			var c := RDPipelineSpecializationConstant.new()
			c.constant_id = 0
			c.value = sc
			p.specialization_constants = [c]
		return p
	var hg := RDHitGroup.new()
	hg.closest_hit_shader = mk.call(ch)
	var hg2 := RDHitGroup.new()
	hg2.closest_hit_shader = mk.call(ch)
	hg2.any_hit_shader = mk.call(ch)
	pipe = rd.raytracing_pipeline_create([mk.call(rg, 2.0)], [mk.call(ms)], [hg, hg2], 1)
	check("ray tracing pipeline created", pipe.is_valid())
	if not pipe.is_valid():
		return
	sbt = rd.hit_sbt_create(pipe, 4)
	r0 = rd.hit_sbt_range_alloc(sbt, 1)
	r1 = rd.hit_sbt_range_alloc(sbt, 1)
	rd.hit_sbt_range_update(sbt, r0, 0, PackedInt32Array([0]))
	rd.hit_sbt_range_update(sbt, r1, 0, PackedInt32Array([1]))

func rt(tlas: RID, blas: RID, blas_n: RID) -> void:
	var ST := RenderingDevice.UNIFORM_TYPE_STORAGE_BUFFER
	var AS := RenderingDevice.UNIFORM_TYPE_ACCELERATION_STRUCTURE
	if not pipe.is_valid():
		return
	var out := rd.storage_buffer_create(N * N * 32)
	var pset := rd.uniform_set_create([uni(AS, 0, tlas), uni(ST, 1, out)], rg, 0)
	var go := func(p: Array):
		var l := rd.raytracing_list_begin()
		rd.raytracing_list_bind_raytracing_pipeline(l, pipe)
		rd.raytracing_list_bind_uniform_set(l, pset, 0)
		rd.raytracing_list_set_push_constant(l, push(p), 16)
		rd.raytracing_list_trace_rays(l, 0, sbt, N, N, 1)
		rd.raytracing_list_end()
	rd.tlas_build(tlas, [inst(blas, Vector3(0, 0, 0), 7, 255, r0), inst(blas, Vector3(3, 0, 1), 42, 255, r0)])
	go.call([5.0, 255.0, 0, 0])
	var data := rd.buffer_get_data(out)
	compare("ray tracing pipeline", data, 0, 1)
	check("specialization constant in raygen", is_equal_approx(data.to_float32_array()[6], 2.0), data.to_float32_array()[6])
	check("push constant in raygen", is_equal_approx(data.to_float32_array()[7], 5.0), data.to_float32_array()[7])
	rd.tlas_build(tlas, [inst(blas_n, Vector3(0, 0, 0), 7, 255, r1), inst(blas_n, Vector3(3, 0, 1), 42, 255, r1)])
	go.call([5.0, 255.0, 0, 0])
	var f := rd.buffer_get_data(out).to_float32_array()
	var ids := {}
	for i in N * N:
		if f[i * 8] >= 0:
			ids[int(f[i * 8 + 1])] = true
	check("any hit shader rejects id 7", ids.keys() == [42], ids.keys())

func raster(tlas: RID, blas: RID) -> void:
	var AS := RenderingDevice.UNIFORM_TYPE_ACCELERATION_STRUCTURE
	var sh := compile({RenderingDevice.SHADER_STAGE_VERTEX: file("q.vert"), RenderingDevice.SHADER_STAGE_FRAGMENT: file("q.frag")})
	var tf := RDTextureFormat.new()
	tf.width = N
	tf.height = N
	tf.format = RenderingDevice.DATA_FORMAT_R32G32B32A32_SFLOAT
	tf.usage_bits = RenderingDevice.TEXTURE_USAGE_COLOR_ATTACHMENT_BIT | RenderingDevice.TEXTURE_USAGE_CAN_COPY_FROM_BIT
	var tex := rd.texture_create(tf, RDTextureView.new())
	var fb := rd.framebuffer_create([tex])
	var bl := RDPipelineColorBlendState.new()
	bl.attachments = [RDPipelineColorBlendStateAttachment.new()]
	var pipe := rd.render_pipeline_create(sh, rd.framebuffer_get_format(fb), -1, RenderingDevice.RENDER_PRIMITIVE_TRIANGLES, RDPipelineRasterizationState.new(), RDPipelineMultisampleState.new(), RDPipelineDepthStencilState.new(), bl)
	var uset := rd.uniform_set_create([uni(AS, 0, tlas)], sh, 0)
	rd.tlas_build(tlas, [inst(blas, Vector3(0, 0, 0), 7), inst(blas, Vector3(3, 0, 1), 42)])
	var dl := rd.draw_list_begin(fb, RenderingDevice.DRAW_CLEAR_COLOR_ALL, PackedColorArray([Color(9, 9, 9, 9)]))
	rd.draw_list_bind_render_pipeline(dl, pipe)
	rd.draw_list_bind_uniform_set(dl, uset, 0)
	rd.draw_list_draw(dl, false, 1, 3)
	rd.draw_list_end()
	var f := rd.texture_get_data(tex, 0).to_float32_array()
	var bad := 0
	var hits := 0
	var first := ""
	for y in N:
		for x in N:
			var o := (y * N + x) * 4
			var e := expected(x, y, 0, 1)
			var ok: bool = f[o] < 0 if e.is_empty() else (absf(f[o] - e[0]) < 1e-3 and int(f[o + 1]) == e[1])
			hits += 0 if e.is_empty() else 1
			if not ok:
				bad += 1
				if first == "":
					first = "at %d,%d expected %s got %s" % [x, y, e, f.slice(o, o + 4)]
	check("fragment shader ray query (%d hits)" % hits, bad == 0, "%d wrong; %s" % [bad, first])

func extras(blas: RID) -> void:
	var ST := RenderingDevice.UNIFORM_TYPE_STORAGE_BUFFER
	var AS := RenderingDevice.UNIFORM_TYPE_ACCELERATION_STRUCTURE
	# Two shapes in one structure, from one shared buffer: the second at a byte offset, 16-bit indices, a wider stride, back-facing.
	var floats := PackedFloat32Array([99, 99, 99, 99])
	for v in [Vector3(-1, -1, 0), Vector3(1, -1, 0), Vector3(-1, 1, 0), Vector3(1, -1, -2), Vector3(-1, -1, -2), Vector3(-1, 1, -2)]:
		floats.append_array([v.x, v.y, v.z, 77.0])
	var bytes := floats.to_byte_array()
	var bits := RenderingDevice.BUFFER_CREATION_ACCELERATION_STRUCTURE_BUILD_INPUT_READ_ONLY_BIT
	var vb := rd.vertex_buffer_create(bytes.size(), bytes, bits)
	var idx := PackedByteArray([0, 0, 1, 0, 2, 0, 0, 0])
	var ib := rd.index_buffer_create(4, RenderingDevice.INDEX_BUFFER_FORMAT_UINT16, idx, false, bits)
	var gs: Array[RDAccelerationStructureGeometry] = []
	for k in 2:
		var g := RDAccelerationStructureGeometry.new()
		g.vertex_buffer = vb
		g.vertex_offset = 16 + 48 * k
		g.vertex_stride = 16
		g.vertex_count = 3
		g.vertex_format = RenderingDevice.DATA_FORMAT_R32G32B32_SFLOAT
		g.index_buffer = ib
		g.index_count = 3
		gs.append(g)
	var multi := rd.blas_create(gs, 0)
	rd.blas_build(multi)
	var tlas := rd.tlas_create(64, 0)
	var cs := compile({RenderingDevice.SHADER_STAGE_COMPUTE: file("extra.comp")})
	var out := rd.storage_buffer_create(256)
	var cset := rd.uniform_set_create([uni(AS, 0, tlas), uni(ST, 1, out)], cs, 0)
	var cp := rd.compute_pipeline_create(cs)
	var list := []
	for i in 60:
		list.append(inst(blas, Vector3(100 + 3 * i, 0, 0), i))
	list.append(inst(multi, Vector3(0, 0, 0), 1234567, 0x0f))
	list.append(inst(blas, Vector3(0, 0, -5), 9, 0xf0))
	rd.tlas_build(tlas, list)
	var cl := rd.compute_list_begin()
	rd.compute_list_bind_compute_pipeline(cl, cp)
	rd.compute_list_bind_uniform_set(cl, cset, 0)
	rd.compute_list_dispatch(cl, 1, 1, 1)
	rd.compute_list_end()
	var f := rd.buffer_get_data(out).to_float32_array()
	check("mask 0x0f: nearest shape of two", is_equal_approx(f[0], 5) and f[1] == 0 and f[2] == 1 and f[3] == 60, f.slice(0, 8))
	check("mask 0x0f: large custom index", f[4] == 1234567.0, f[4])
	check("candidate values, second shape (offset, 16-bit indices)", is_equal_approx(f[8], 7) and f[9] == 1 and f[10] == 0 and f[11] == 60 and f[12] == 1234567.0 and absf(f[13] - 0.625) < 1e-3 and absf(f[14] - 0.25) < 1e-3, f.slice(8, 16))
	check("candidate count", f[15] == 2, f[15])
	check("mask 0xf0: other instance", is_equal_approx(f[16], 10) and f[19] == 61 and f[20] == 9, f.slice(16, 24))
	check("object space origin and transform", absf(f[24] + 0.75) < 1e-3 and absf(f[25] - 10) < 1e-3 and absf(f[26] + 5) < 1e-3, f.slice(24, 32))

	# A pipeline with neither hit groups nor miss payload use: everything is a miss.
	var s2 := compile({RenderingDevice.SHADER_STAGE_RAYGEN: file("trace.rgen"), RenderingDevice.SHADER_STAGE_MISS: file("trace.rmiss")})
	var a := RDPipelineShader.new()
	a.shader = s2
	var p2 := rd.raytracing_pipeline_create([a], [a], [], 1)
	check("pipeline without hit groups", p2.is_valid())
	if p2.is_valid():
		var out2 := rd.storage_buffer_create(N * N * 32)
		var sbt2 := rd.hit_sbt_create(p2, 1)
		var set2 := rd.uniform_set_create([uni(AS, 0, tlas), uni(ST, 1, out2)], s2, 0)
		var l := rd.raytracing_list_begin()
		rd.raytracing_list_bind_raytracing_pipeline(l, p2)
		rd.raytracing_list_bind_uniform_set(l, set2, 0)
		rd.raytracing_list_set_push_constant(l, push([5.0, 0.0, 0, 0]), 16)
		rd.raytracing_list_trace_rays(l, 0, sbt2, N, N, 1)
		rd.raytracing_list_end()
		var g2 := rd.buffer_get_data(out2).to_float32_array()
		var ok := true
		for i in N * N:
			ok = ok and g2[i * 8] == -1.0 and g2[i * 8 + 7] == 5.0
		check("trace without hit groups", ok, g2.slice(0, 8))
