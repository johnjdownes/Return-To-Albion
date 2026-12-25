extends Node3D
# Measures what rays make of things that are not solid, and of lamps that burn in a bowl. Prints a line for each check.
# User args: out=PREFIX (saves the pictures)  frames=N

const RT := "rendering/ray_tracing/"
var args := {}
var failed := 0
var camera: Camera3D
var room: Node3D

func set_rays(reflections: int, shader: bool, lamps: int) -> void:
	ProjectSettings.set_setting(RT + "reflections/quality", reflections)
	ProjectSettings.set_setting(RT + "shader_rays", shader)
	ProjectSettings.set_setting(RT + "lamp_shadows/quality", lamps)

func shader_material(code: String) -> ShaderMaterial:
	var m := ShaderMaterial.new()
	m.shader = Shader.new()
	m.shader.code = code
	return m

func plain(color: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	return m

func box(at: Vector3, size: Vector3, mat: Material) -> MeshInstance3D:
	var n := MeshInstance3D.new()
	n.mesh = BoxMesh.new()
	(n.mesh as BoxMesh).size = size
	n.position = at
	n.material_override = mat
	room.add_child(n)
	return n

func lamp(at: Vector3, energy: float, reach: float, clear := 0.0, near_mask := 0xFFFFFFFF) -> OmniLight3D:
	var l := OmniLight3D.new()
	l.position = at
	l.omni_range = reach
	l.light_energy = energy
	l.light_specular = 0.0
	room.add_child(l)
	RenderingServer.light_set_ray_traced_shadow(l.get_base(), true, 0.0, clear, near_mask)
	return l

func start(eye: Vector3, target: Vector3, ambient := 0.0) -> void:
	if room:
		room.free()
	room = Node3D.new()
	add_child(room)
	camera = Camera3D.new()
	room.add_child(camera)
	camera.look_at_from_position(eye, target, Vector3.UP if absf((target - eye).normalized().y) < 0.9 else Vector3.FORWARD)
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color.BLACK
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color.WHITE
	env.ambient_light_energy = ambient
	var world := WorldEnvironment.new()
	world.environment = env
	room.add_child(world)

func picture(label: String) -> Image:
	for i in int(args.get("frames", "20")):
		await get_tree().process_frame
	await RenderingServer.frame_post_draw
	var image := get_viewport().get_texture().get_image()
	if args.has("out"):
		image.save_png(str(args["out"]) + label + ".png")
	return image

## The mean color around where a place is on screen.
func read(image: Image, at: Vector3) -> Vector3:
	var middle := Vector2i(camera.unproject_position(at))
	var total := Vector3.ZERO
	for y in range(-3, 4):
		for x in range(-3, 4):
			var c := image.get_pixelv(middle + Vector2i(x, y)).srgb_to_linear()
			total += Vector3(c.r, c.g, c.b)
	return total / 49.0

func check(label: String, seen: Vector3, wanted: Vector3, slack := 0.05) -> void:
	var good := (seen - wanted).abs()[(seen - wanted).abs().max_axis_index()] <= slack
	failed += 0 if good else 1
	print("PASS " if good else "FAIL ", label, ": ", seen.snappedf(0.001), " wanted ", wanted)

func sprite(at: Vector3, size: Vector2, color: Color, texture := -1, roll := 0.0, facing := Vector3.ZERO, straight := false) -> PackedFloat32Array:
	return PackedFloat32Array([at.x, at.y, at.z, texture, size.x, size.y, roll, color.a, 0.0, 0.0, 1.0, 1.0, color.r, color.g, color.b, 1.0 if straight else 0.0, facing.x, facing.y, facing.z, 0.0])

## Everything is behind the camera, which looks into a mirror.
func veils(by_shader: bool) -> void:
	set_rays(0 if by_shader else 2, by_shader, 0)
	start(Vector3.ZERO, Vector3.FORWARD)
	var mirror := plain(Color.WHITE)
	mirror.metallic = 1.0
	mirror.roughness = 0.0
	box(Vector3(0, 0, -2.05), Vector3(8, 5, 0.1), shader_material(MIRROR) if by_shader else mirror)
	var wall := plain(Color.BLACK)
	wall.emission_enabled = true
	wall.emission = Color(0.5, 0.5, 0.5).linear_to_srgb()
	box(Vector3(0, 0, 4), Vector3(20, 12, 0.1), wall)

	var glass := plain(Color(1.0, 0.0, 0.0, 0.5))
	glass.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	glass.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	box(Vector3(-2.4, 0.8, 2), Vector3(0.6, 0.6, 0.02), glass).mesh = QuadMesh.new()
	var lit := plain(Color(1.0, 1.0, 1.0, 0.5))
	lit.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	var pane := box(Vector3(-2.4, -0.8, 2), Vector3.ONE, lit)
	pane.mesh = QuadMesh.new()
	pane.rotation.y = PI
	lamp(Vector3(-2.4, -0.8, 1.0), 0.5, 1.5)

	# A texture that is red on its left, blue on its right, and clear at the bottom.
	var image := Image.create(32, 32, true, Image.FORMAT_RGBA8)
	for y in 32:
		for x in 32:
			image.set_pixel(x, y, Color(1.0 if x < 16 else 0.0, 0.0, 0.0 if x < 16 else 1.0, 1.0 if y < 16 else 0.0))
	image.generate_mipmaps()
	var texture := ImageTexture.create_from_image(image)
	var size := Vector2(0.3, 0.3)
	var sprites := PackedFloat32Array()
	sprites.append_array(sprite(Vector3(-1.2, 0.8, 2), size, Color(0, 0, 0, 0.5))) # Smoke.
	sprites.append_array(sprite(Vector3(-1.2, -0.8, 2), size, Color(0, 0.3, 0, 0))) # A flame.
	sprites.append_array(sprite(Vector3(0, 0.8, 2.4), size * 1.5, Color(1, 0, 0, 1)))
	sprites.append_array(sprite(Vector3(0, 0.8, 1.6), size, Color(0, 1, 0, 1))) # In front of the red one.
	sprites.append_array(sprite(Vector3(1.4, 0.8, 2), size, Color(1, 1, 1, 1), 0, 0.0, Vector3.BACK, true))
	sprites.append_array(sprite(Vector3(1.4, -0.8, 2), size, Color(1, 1, 1, 1), 0, PI / 2, Vector3.FORWARD, true))
	for i in 12: # More than are kept in order: thin smoke, layer upon layer.
		sprites.append_array(sprite(Vector3(2.6, 0.8, 1.5 + i * 0.1), size, Color(0.0, 0.0, 0.0, 0.1)))
	sprites.append_array(sprite(Vector3(0, -0.8, 2), size, Color(1, 0, 0, 1), -1, 0.0, Vector3.RIGHT)) # Edge on.
	sprites.append_array(sprite(Vector3(2.6, -0.8, 2), size, Color(-0.2, 0.0, -9.0, 0))) # Takes light away.
	sprites.append_array(sprite(Vector3(-0.6, 0.0, 2), size, Color(-0.2, -0.05, 0.0, 0.5))) # And hides some as well.
	RenderingServer.scenario_set_ray_traced_glow(get_world_3d().scenario, sprites, [texture.get_rid()])

	var seen := await picture("veils_shader" if by_shader else "veils")
	var at := func(x: float, y: float) -> Vector3: return read(seen, Vector3(x, y, -6)) # Its image in the mirror.
	var by := " (shader)" if by_shader else ""
	check("bare wall" + by, at.call(-1.8, 0.0), Vector3(0.5, 0.5, 0.5))
	check("glass" + by, at.call(-2.4, 0.8), Vector3(0.75, 0.25, 0.25))
	var pale: Vector3 = at.call(-2.4, -0.8)
	check("glass in lamplight" + by, pale, Vector3.ONE * 0.41, 0.12)
	check("smoke" + by, at.call(-1.2, 0.8), Vector3(0.25, 0.25, 0.25))
	check("flame" + by, at.call(-1.2, -0.8), Vector3(0.5, 0.8, 0.5))
	check("near before far" + by, at.call(0.0, 0.8), Vector3(0, 1, 0))
	# Facing back along +z its right is engine right, cross(facing, up): -x.
	check("flat, left half" + by, at.call(1.4 + 0.15, 0.95), Vector3(1, 0, 0))
	check("flat, right half" + by, at.call(1.4 - 0.15, 0.95), Vector3(0, 0, 1))
	check("flat, clear part" + by, at.call(1.4, 0.65), Vector3(0.5, 0.5, 0.5))
	# Facing -z engine right is +x and up is +y. A quarter turn sends its right up and its up to -x.
	check("turned, left half" + by, at.call(1.4 - 0.15, -0.95), Vector3(1, 0, 0))
	check("turned, right half" + by, at.call(1.4 - 0.15, -0.65), Vector3(0, 0, 1))
	check("turned, clear part" + by, at.call(1.4 + 0.15, -0.8), Vector3(0.5, 0.5, 0.5))
	check("many layers" + by, at.call(2.6, 0.8), Vector3.ONE * 0.5 * pow(0.9, 12), 0.03)
	check("takes light" + by, at.call(2.6, -0.8), Vector3(0.3, 0.5, 0.0))
	check("takes light and hides" + by, at.call(-0.6, 0.0), Vector3(0.05, 0.2, 0.25))
	check("edge on" + by, at.call(0.0, -0.8), Vector3(0.5, 0.5, 0.5))
	RenderingServer.scenario_set_ray_traced_glow(get_world_3d().scenario, PackedFloat32Array(), [])

const MIRROR := """
shader_type spatial;
render_mode unshaded;
varying vec3 world;
void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec3 way = reflect(normalize(world - CAMERA_POSITION_WORLD), vec3(0.0, 0.0, 1.0));
	vec3 from = world + vec3(0.0, 0.0, 0.02);
	vec4 seen = trace_light(from, way, 100.0);
	vec4 veil = trace_veil(from, way, seen.a > 0.0 ? seen.a : 100.0);
	ALBEDO = seen.rgb * veil.a + veil.rgb;
}"""

## A mirror at z = -2 and what it shows of a wall behind the camera.
func before_mirror(by_shader: bool, ambient: float, wall_z: float, eye := Vector3.ZERO) -> void:
	set_rays(0 if by_shader else 2, by_shader, 0)
	start(eye, eye + Vector3.FORWARD, ambient)
	var mirror := plain(Color.WHITE)
	mirror.metallic = 1.0
	mirror.roughness = 0.0
	box(Vector3(0, eye.y, -2.05), Vector3(16, 12, 0.1), shader_material(MIRROR) if by_shader else mirror)
	glowing(Vector3(0, 0, wall_z + 0.05), Vector3(30, 30, 0.1))

func glowing(at: Vector3, size: Vector3) -> void:
	var wall := plain(Color.BLACK)
	wall.emission_enabled = true
	wall.emission = Color(0.5, 0.5, 0.5).linear_to_srgb()
	box(at, size, wall)

## Haze lies over what a mirror shows, by the way from the mirror. The floor is on screen too, and draws haze itself.
func haze(by_shader: bool) -> void:
	before_mirror(by_shader, 0.0, 4.0)
	box(Vector3(0, -0.55, -1), Vector3(4, 0.1, 1.9), shader_material("""
shader_type spatial;
render_mode unshaded;
varying vec3 world;
void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec3 way = world - CAMERA_POSITION_WORLD;
	float through = exp(-0.3 * length(way));
	ALBEDO = vec3(0.5) * through + vec3(0.0, 0.6 * max(normalize(way).z, 0.0), 0.0) * (1.0 - through);
}"""))
	var numbers := PackedFloat32Array([3, 3, 3, 0, 0.1, 1, 1000, 1e6, 0, 0, 0, 0, 0, 0, 1, 0])
	for i in 16:
		numbers.append_array([0.0, 0.6 * i / 15.0, 0.0])
	RenderingServer.scenario_set_ray_traced_haze(get_world_3d().scenario, numbers)
	var seen := await picture("haze_shader" if by_shader else "haze")
	RenderingServer.scenario_set_ray_traced_haze(get_world_3d().scenario, PackedFloat32Array())
	var by := " (shader)" if by_shader else ""
	var wanted := func(distance: float, along: float) -> Vector3:
		var through := exp(-0.3 * distance)
		return Vector3.ONE * 0.5 * through + Vector3(0, 0.6 * along, 0) * (1.0 - through)
	check("haze before a wall" + by, read(seen, Vector3(0, 0, -8)), wanted.call(6.0, 1.0))
	check("haze before a place on screen" + by, read(seen, Vector3(0, -0.5, -3)), wanted.call(1.014, 0.986))
	var without := await picture("haze_none")
	check("no haze" + by, read(without, Vector3(0, 0, -8)), Vector3.ONE * 0.5)

## Water behind the camera: it hides more the longer the way through it, and mirrors the sky.
func water(by_shader: bool) -> void:
	before_mirror(by_shader, 0.2, 8.0, Vector3(0, 2, 0))
	glowing(Vector3(0, -2.05, 3), Vector3(30, 0.1, 9)) # The bed.
	var sheet := shader_material("""
shader_type spatial;
render_mode blend_mix, unshaded;
uniform bool ray_traced_see_through = true;
uniform vec4 ray_traced_albedo = vec4(0.0, 1.0, 0.0, 0.0);
uniform float ray_traced_absorption = 0.5;
void fragment() { ALPHA = 0.5; }""")
	box(Vector3(0, -1, 3), Vector3.ONE, sheet).mesh = PlaneMesh.new()
	(room.get_child(-1) as MeshInstance3D).scale = Vector3(1.5, 1, 1.5)
	box(Vector3(1, 4, 2), Vector3.ONE, sheet).mesh = PlaneMesh.new() # Above, so rays only meet it from below.
	var seen := await picture("water_shader" if by_shader else "water")
	var by := " (shader)" if by_shader else ""
	var steep := 3.0 / Vector3(0, 3, 7).length()
	var mirrors := 0.02 + 0.98 * pow(1.0 - steep, 5.0)
	var through := exp(-0.5 / steep)
	check("water" + by, read(seen, Vector3(0, -1, -7)),
		Vector3.ONE * (0.5 * through * (1.0 - mirrors) + 0.2 * mirrors) + Vector3(0, 0.2 * (1.0 - through) * (1.0 - mirrors), 0), 0.03)
	check("bed beside it" + by, read(seen, Vector3(4, -2, -7)), Vector3.ONE * 0.5)
	check("water from below" + by, read(seen, Vector3(2, 6, -12)), Vector3.ONE * 0.5)

## Behind the camera, one patch is lit by a single lamp and one by six that add up to it. In the mirror they are alike.
func many_lamps() -> void:
	set_rays(2, false, 0)
	start(Vector3.ZERO, Vector3.FORWARD)
	var mirror := plain(Color.WHITE)
	mirror.metallic = 1.0
	mirror.roughness = 0.0
	box(Vector3(0, 0, -2.05), Vector3(8, 5, 0.1), mirror)
	box(Vector3(-1.2, 0, 3), Vector3(1, 1, 0.1), plain(Color.WHITE))
	box(Vector3(1.2, 0, 3), Vector3(1, 1, 0.1), plain(Color.WHITE))
	box(Vector3(0, 0, 2.5), Vector3(0.1, 4, 1.4), plain(Color.BLACK))
	lamp(Vector3(-1.2, 0, 2), 0.3, 2.0).layers = 0
	for i in 6:
		lamp(Vector3(1.2, 0, 2), 0.05, 2.0).layers = 0
	args["frames"] = str(maxi(int(args.get("frames", "20")), 30))
	var seen := await picture("lamps")
	var one := read(seen, Vector3(-1.2, 0, -7))
	check("six lamps as one", read(seen, Vector3(1.2, 0, -7)), one, 0.02)
	check("one lamp shines", Vector3.ONE * one.x, Vector3.ONE * 0.24, 0.1)

## A lamp in a bowl, with a pillar farther off and someone close to it. Half of the floor is seen through a clear sheet
## whose shader traces rays, so its shadows have to be the same.
func bowl() -> void:
	for clear: float in [0.0, 0.7]:
		set_rays(0, true, 3)
		start(Vector3(0, 7, 0), Vector3.ZERO)
		box(Vector3(0, -0.05, 0), Vector3(10, 0.1, 10), plain(Color.WHITE)).layers = 1
		box(Vector3(0, 0.75, 0), Vector3(0.7, 0.05, 0.7), plain(Color.WHITE)).layers = 1 # The bowl.
		box(Vector3(2, 0.5, 0), Vector3(0.1, 1.0, 0.5), plain(Color.WHITE)).layers = 1 # Scenery.
		box(Vector3(-0.5, 0.9, 0), Vector3(0.05, 0.5, 0.2), plain(Color.WHITE)).layers = 2 # Someone.
		lamp(Vector3(0, 1, 0), 2.0, 8.0, clear, 2)
		var sheet := box(Vector3(0, 0.005, 2.5), Vector3(10, 0.0, 5), shader_material("""
shader_type spatial;
render_mode blend_mix, depth_draw_never, specular_disabled;
void fragment() {
	ALBEDO = vec3(1.0) * (1.0 + trace_light(vec3(0.0, 50.0, 0.0), vec3(0.0, 1.0, 0.0), 1.0).r * 0.0);
	ALPHA = 1.0;
}"""))
		sheet.mesh = PlaneMesh.new()
		(sheet.mesh as PlaneMesh).size = Vector2(10, 5)
		var seen := await picture("bowl_%s" % clear)
		var by := ", clear radius %s" % clear
		for side in [["", -0.12], [" through a sheet", 0.12]]:
			var z: float = side[1]
			var open := read(seen, Vector3(0.05, 0, z * 20.0)).x
			check("lit floor" + by + side[0], Vector3(1.0 if open > 0.05 else 0.0, 0, 0), Vector3(1, 0, 0))
			var beside := read(seen, Vector3(0.55, 0, z * 0.9)).x # In the bowl's shadow.
			check("under the bowl" + by + side[0], Vector3(1.0 if beside > 0.1 else 0.0, 0, 0), Vector3(0.0 if clear == 0.0 else 1.0, 0, 0))
			check("behind scenery" + by + side[0], read(seen, Vector3(2.6, 0, z)), Vector3.ZERO, 0.02)
			check("behind someone" + by + side[0], read(seen, Vector3(-2.0, 0, z * 0.5)), Vector3.ZERO, 0.02)

func _ready() -> void:
	for a in OS.get_cmdline_user_args():
		var p := a.split("=")
		args[p[0]] = p[1] if p.size() > 1 else "1"
	print("status: ", ProjectSettings.get_setting(RT + "status", "missing"))
	await veils(false)
	await veils(true)
	for by_shader: bool in [false, true]:
		await haze(by_shader)
		await water(by_shader)
	await many_lamps()
	await bowl()
	print("%d failed" % failed)
	get_tree().quit(1 if failed else 0)
