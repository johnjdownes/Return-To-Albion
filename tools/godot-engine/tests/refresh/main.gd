extends Node3D
## Checks the engine calls viewport_refresh_sdfgi and viewport_drop_temporal_history. Exits with 1 if one failed.
##
## SDFGI: a red wall arrives after the cascades were made. Its bounce must be missing from the floor before the
## refresh (else there is nothing to test) and be there after it.
## Camera cut: a view that cut and dropped its history must draw what a view made in that frame draws, closer than one
## that cut without dropping it.

const SIZE := Vector2i(320, 180)
const EYE := Vector3(0, 1.5, 4)
const FAR_EYE := Vector3(3.0, 2.5, 3.0)

var failed := false


func _ready() -> void:
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-35, 60, 0)
	sun.shadow_enabled = true
	add_child(sun)
	box(Vector3(12, 0.4, 12), Vector3(0, -0.2, 0), Color(0.45, 0.45, 0.45))
	box(Vector3(0.8, 0.8, 0.8), Vector3(0, 0.4, 0), Color(0.45, 0.45, 0.45))
	RenderingServer.environment_set_sdfgi_frames_to_converge(RenderingServer.ENV_SDFGI_CONVERGE_IN_5_FRAMES)
	RenderingServer.environment_set_sdfgi_frames_to_update_light(RenderingServer.ENV_SDFGI_UPDATE_LIGHT_IN_1_FRAME)
	await late_geometry()
	await camera_cut("TAA", func(view: SubViewport) -> void: view.use_taa = true)
	await camera_cut("FSR 2", func(view: SubViewport) -> void:
		view.scaling_3d_mode = Viewport.SCALING_3D_MODE_FSR2
		view.scaling_3d_scale = 0.67)
	print("FAILED" if failed else "all passed")
	get_tree().quit(1 if failed else 0)


func late_geometry() -> void:
	var view := make_view(true)
	await frames(30)
	var wall := box(Vector3(0.4, 3, 5), Vector3(-1.8, 1.5, 0), Color.RED)
	await frames(12)
	var before := redness(view.get_texture().get_image())
	RenderingServer.viewport_refresh_sdfgi(view.get_viewport_rid(), wall.global_transform * wall.get_aabb())
	await frames(20)
	var after := redness(view.get_texture().get_image())
	check("SDFGI takes in late geometry", before < 0.002 and after > 0.01, "redness of the floor %.4f, then %.4f" % [before, after])
	view.queue_free()


func camera_cut(what: String, set_up: Callable) -> void:
	var kept := make_view(false)
	var dropped := make_view(false)
	set_up.call(kept)
	set_up.call(dropped)
	await frames(20)
	for view: SubViewport in [kept, dropped]:
		view.get_camera_3d().look_at_from_position(FAR_EYE, Vector3(-1, 0.6, 0))
	RenderingServer.viewport_drop_temporal_history(dropped.get_viewport_rid())
	var fresh := make_view(false)
	set_up.call(fresh)
	fresh.get_camera_3d().look_at_from_position(FAR_EYE, Vector3(-1, 0.6, 0))
	await frames(1)
	var want := fresh.get_texture().get_image()
	var with_drop := difference(dropped.get_texture().get_image(), want)
	var without := difference(kept.get_texture().get_image(), want)
	check(what + " starts over at a camera cut", with_drop < 0.0005 and with_drop < without, "difference from a new view %.5f, %.5f without the call" % [with_drop, without])
	for view: SubViewport in [kept, dropped, fresh]:
		view.queue_free()


func make_view(sdfgi: bool) -> SubViewport:
	var environment := Environment.new()
	environment.background_mode = Environment.BG_COLOR
	environment.background_color = Color.BLACK
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_DISABLED
	environment.sdfgi_enabled = sdfgi
	environment.sdfgi_min_cell_size = 0.1
	environment.sdfgi_energy = 3.0
	environment.sdfgi_read_sky_light = false
	var camera := Camera3D.new()
	camera.environment = environment
	var view := SubViewport.new()
	view.size = SIZE
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	view.add_child(camera)
	add_child(view)
	camera.look_at_from_position(EYE, Vector3(0, 0.8, 0))
	camera.current = true
	return view


func box(size: Vector3, at: Vector3, colour: Color) -> MeshInstance3D:
	var instance := MeshInstance3D.new()
	var mesh := BoxMesh.new()
	mesh.size = size
	instance.mesh = mesh
	var material := StandardMaterial3D.new()
	material.albedo_color = colour
	instance.material_override = material
	instance.position = at
	add_child(instance)
	return instance


func frames(count: int) -> void:
	for i in count:
		await RenderingServer.frame_post_draw


func redness(image: Image) -> float:
	# The floor between the wall and the camera.
	var sum := 0.0
	for y in range(125, 150):
		for x in range(170, 220):
			var pixel := image.get_pixel(x, y)
			sum += pixel.r - pixel.g
	return sum / (25 * 50)


func difference(a: Image, b: Image) -> float:
	var sum := 0.0
	for y in SIZE.y:
		for x in SIZE.x:
			var p := a.get_pixel(x, y)
			var q := b.get_pixel(x, y)
			sum += absf(p.r - q.r) + absf(p.g - q.g) + absf(p.b - q.b)
	return sum / (3 * SIZE.x * SIZE.y)


func check(what: String, passed: bool, detail: String) -> void:
	failed = failed or not passed
	print("%s  %s: %s" % ["ok  " if passed else "FAIL", what, detail])
