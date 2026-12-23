extends Node3D
# Draws one scene with the sun traced and with ordinary shadow maps, and saves both.
# User args: out=PREFIX  soft=DEG  scale=RENDER_SCALE  msaa=N

const KEY := "rendering/lights_and_shadows/directional_shadow/ray_traced/"
var args := {}
var box_shader := Shader.new()

func material(color: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	return m

func add(mesh: Mesh, at: Vector3, mat: Material) -> MeshInstance3D:
	var n := MeshInstance3D.new()
	n.mesh = mesh
	n.position = at
	n.material_override = mat
	add_child(n)
	return n

func box(size: Vector3) -> BoxMesh:
	var b := BoxMesh.new()
	b.size = size
	return b

func skinned() -> void:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for y in 8:
		for side in 4:
			var a0 := side * PI / 2.0
			var a1 := (side + 1) * PI / 2.0
			for c: Vector2 in [Vector2(a0, y), Vector2(a1, y), Vector2(a0, y + 1), Vector2(a1, y), Vector2(a1, y + 1), Vector2(a0, y + 1)]:
				var w := c.y / 8.0
				st.set_bones(PackedInt32Array([0, 1, 0, 0]))
				st.set_weights(PackedFloat32Array([1.0 - w, w, 0.0, 0.0]))
				st.set_normal(Vector3(cos(c.x), 0, sin(c.x)))
				st.add_vertex(Vector3(cos(c.x) * 0.15, c.y * 0.25, sin(c.x) * 0.15))
	var skeleton := Skeleton3D.new()
	skeleton.add_bone("a")
	skeleton.add_bone("b")
	skeleton.position = Vector3(-1.8, 0, 2.5)
	add_child(skeleton)
	var n := MeshInstance3D.new()
	n.mesh = st.commit()
	n.material_override = material(Color.ORANGE)
	n.skeleton = NodePath("..")
	skeleton.add_child(n)
	skeleton.set_bone_pose_position(1, Vector3(0.9, 0, 0))

func _ready() -> void:
	for a in OS.get_cmdline_user_args():
		var p := a.split("=")
		args[p[0]] = p[1] if p.size() > 1 else "1"
	print("status: ", ProjectSettings.get_setting(KEY + "status", "missing"))
	if args.has("soft"):
		ProjectSettings.set_setting(KEY + "sun_angle_degrees", float(args["soft"]))
	get_viewport().scaling_3d_scale = float(args.get("scale", "1"))
	get_viewport().msaa_3d = int(args.get("msaa", "0")) as Viewport.MSAA

	add(box(Vector3(30, 0.2, 30)), Vector3(0, -0.1, 0), material(Color(0.8, 0.8, 0.8)))
	add(box(Vector3(1, 1, 1)), Vector3(0, 0.5, 0), material(Color.CRIMSON))
	var ball := SphereMesh.new()
	ball.radius = 0.5
	ball.height = 1.0
	add(ball, Vector3(1.8, 1.2, 0), material(Color.STEEL_BLUE))

	# A cut-out card: only its checks may cast.
	box_shader.code = "shader_type spatial; render_mode cull_disabled; void fragment() { ALBEDO = vec3(0.2, 0.6, 0.2); vec2 c = floor(UV * 6.0); if (mod(c.x + c.y, 2.0) < 0.5) { discard; } }"
	var card_material := ShaderMaterial.new()
	card_material.shader = box_shader
	var quad := QuadMesh.new()
	quad.size = Vector2(1.4, 1.4)
	add(quad, Vector3(-1.4, 0.8, -1.4), card_material)

	# Cast-only, marked solid.
	var solid := Shader.new()
	solid.code = "shader_type spatial; render_mode unshaded, cull_disabled; uniform bool ray_traced_solid_caster = true; void fragment() { bool gone = !IN_SHADOW_PASS; ALBEDO = vec3(0.0); if (gone) { discard; } }"
	var solid_material := ShaderMaterial.new()
	solid_material.shader = solid
	var hidden := add(box(Vector3(0.3, 0.3, 0.3)), Vector3(3.4, 1.2, 1.4), solid_material)
	hidden.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_SHADOWS_ONLY

	# Glass standing in the box's shadow and out of it.
	var glass := material(Color(0.4, 0.8, 1.0, 0.5))
	glass.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	var pane := add(box(Vector3(2.5, 0.6, 0.02)), Vector3(0.9, 0.3, 1.2), glass)
	pane.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

	var many := MultiMesh.new()
	many.transform_format = MultiMesh.TRANSFORM_3D
	many.mesh = box(Vector3(0.2, 0.9, 0.2))
	many.mesh.material = material(Color.GOLD)
	many.instance_count = 24
	var buffer := PackedFloat32Array()
	for i in 24:
		var t := Transform3D(Basis(Vector3.UP, i * 0.3), Vector3(-5.0 + i * 0.45, 0.45, -3.5 - (i % 3)))
		for r in 3:
			buffer.append_array([t.basis[0][r], t.basis[1][r], t.basis[2][r], t.origin[r]])
	many.buffer = buffer
	var mmi := MultiMeshInstance3D.new()
	mmi.multimesh = many
	add_child(mmi)

	skinned()

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-38, 35, 0)
	sun.shadow_enabled = true
	sun.directional_shadow_max_distance = 40
	add_child(sun)
	var env := WorldEnvironment.new()
	env.environment = Environment.new()
	env.environment.background_mode = Environment.BG_COLOR
	env.environment.background_color = Color(0.4, 0.6, 0.9)
	env.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.environment.ambient_light_color = Color.WHITE
	env.environment.ambient_light_energy = 0.25
	add_child(env)
	var cam := Camera3D.new()
	add_child(cam)
	cam.look_at_from_position(Vector3(0.3, 3.2, 6.0), Vector3(0, 0.3, 0))

	var out: String = args.get("out", "shot")
	for quality in ([3, 0] if args.has("both") else [3]):
		ProjectSettings.set_setting(KEY + "quality", quality)
		for i in 6:
			await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png("user://%s-q%d.png" % [out, quality])
	if args.has("stress"):
		await stress()
	print("saved ", OS.get_user_data_dir())
	get_tree().quit()

func same_as_maps(what: String, limit: float) -> void:
	# The two methods differ only along shadow edges, so few pixels may change much.
	var shots: Array[Image] = []
	for quality in [2, 0]:
		ProjectSettings.set_setting(KEY + "quality", quality)
		for i in 3:
			await RenderingServer.frame_post_draw
		shots.append(get_viewport().get_texture().get_image())
	var far := 0
	for y in shots[0].get_height():
		for x in shots[0].get_width():
			if absf(shots[0].get_pixel(x, y).get_luminance() - shots[1].get_pixel(x, y).get_luminance()) > 0.12:
				far += 1
	var share := far * 100.0 / (shots[0].get_height() * shots[0].get_width())
	print("%s %s: %.2f%% of pixels differ" % ["ok  " if share < limit else "FAIL", what, share])

func stress() -> void:
	await same_as_maps("still scene", 1.0)
	ProjectSettings.set_setting(KEY + "quality", 3)
	var skeleton: Skeleton3D = find_children("*", "Skeleton3D", true, false)[0]
	for i in 20:
		skeleton.set_bone_pose_position(1, Vector3(sin(i * 0.4), 0, cos(i * 0.3)))
		await RenderingServer.frame_post_draw
	await same_as_maps("after bending", 1.0)

	# Meshes made, changed and freed while traced.
	var arrays := box(Vector3(1, 1, 1)).get_mesh_arrays()
	var made: Array[MeshInstance3D] = []
	for i in 12:
		var m := ArrayMesh.new()
		m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays, [], {}, Mesh.ARRAY_FLAG_COMPRESS_ATTRIBUTES if i % 2 else 0)
		made.append(add(m, Vector3(-3 + i % 6, 0.3, 1.5 + i / 6), material(Color.SEA_GREEN)))
		made[-1].scale = Vector3(0.4, 0.9, 0.4)
		await RenderingServer.frame_post_draw
	await same_as_maps("new meshes, compressed and not", 1.5)
	ProjectSettings.set_setting(KEY + "quality", 3)
	for n in made:
		n.queue_free()
		await RenderingServer.frame_post_draw
	made.clear()
	var moving := MultiMesh.new()
	moving.transform_format = MultiMesh.TRANSFORM_3D
	moving.use_colors = true
	moving.mesh = box(Vector3(0.3, 0.3, 0.3))
	moving.instance_count = 3000
	for i in 3000:
		moving.set_instance_transform(i, Transform3D(Basis(), Vector3(i % 60 - 30, 0.15, i / 60 - 45) * Vector3(0.5, 1, 1)))
		moving.set_instance_color(i, Color.WHITE)
	var node := MultiMeshInstance3D.new()
	node.multimesh = moving
	add_child(node)
	await same_as_maps("3000 copies placed one by one", 3.0)
	ProjectSettings.set_setting(KEY + "quality", 3)

	# A second view, with its own size, and a resize.
	var sub := SubViewport.new()
	sub.size = Vector2i(200, 120)
	sub.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	add_child(sub)
	var cam := Camera3D.new()
	sub.add_child(cam)
	cam.look_at_from_position(Vector3(4, 3, 4), Vector3.ZERO)
	for i in 4:
		sub.size += Vector2i(20, 10)
		await RenderingServer.frame_post_draw
	sub.get_texture().get_image().save_png("user://sub.png")
	sub.queue_free()
	node.queue_free()
	await same_as_maps("second view gone", 1.0)
	get_viewport().scaling_3d_scale = 0.6
	get_viewport().use_taa = true
	await same_as_maps("lower resolution with TAA", 1.5)
	print("stress done")
