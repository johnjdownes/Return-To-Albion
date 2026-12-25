extends Node3D
# Draws one room once for each ray tracing effect and saves the pictures.
# User args: out=PREFIX  only=NAME,NAME  frames=N  quality=1..3  move (the camera moves while it draws)
#   flames (a fire in the room, a mirror, and a lit wall behind the camera)  fire=X,Z (where it is)  noglow  nolight (the fire without either)  noatlas (no shadow maps for lamps)

const RT := "rendering/ray_tracing/"
const SUN := "rendering/lights_and_shadows/directional_shadow/ray_traced/quality"
const EFFECTS: Dictionary[String, Array] = {
	"off": [],
	"ao": ["ambient_occlusion/quality"],
	"lamps": ["lamp_shadows/quality"],
	"reflections": ["reflections/quality"],
	"bounce": ["bounced_light/quality"],
	"leaves": ["leaf_shadows"],
	"shader": ["shader_rays"],
	"all": ["ambient_occlusion/quality", "lamp_shadows/quality", "reflections/quality", "bounced_light/quality", "leaf_shadows", "shader_rays"],
}
var args := {}
var camera := Camera3D.new()
var spinner: MeshInstance3D

func material(color: Color, metallic := 0.0, roughness := 1.0) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	m.metallic = metallic
	m.roughness = roughness
	return m

func shader_material(code: String) -> ShaderMaterial:
	var m := ShaderMaterial.new()
	m.shader = Shader.new()
	m.shader.code = code
	return m

func box(at: Vector3, size: Vector3, mat: Material) -> MeshInstance3D:
	var n := MeshInstance3D.new()
	n.mesh = BoxMesh.new()
	(n.mesh as BoxMesh).size = size
	n.position = at
	n.material_override = mat
	add_child(n)
	return n

func checks() -> ImageTexture:
	var image := Image.create(64, 64, true, Image.FORMAT_RGBA8)
	for y in 64:
		for x in 64:
			image.set_pixel(x, y, Color(0.2, 0.7, 0.2, 1.0 if (x / 16 + y / 16) % 2 else 0.0))
	image.generate_mipmaps()
	return ImageTexture.create_from_image(image)

## A surface that is cut out by its texture but drawn with blending, as the game's hair, capes and foliage are.
func blended_cutout() -> ShaderMaterial:
	var m := shader_material("""
shader_type spatial;
render_mode depth_prepass_alpha, cull_disabled;
uniform sampler2D cut;
uniform vec4 color = vec4(0.8);
uniform float rough = 0.9;
uniform float metal = 0.0;
uniform bool holes = false;
void fragment() {
	ALBEDO = color.rgb;
	ROUGHNESS = rough;
	METALLIC = metal;
	ALPHA = holes ? texture(cut, UV * 4.0).a : 1.0;
}""")
	m.set_shader_parameter("cut", checks())
	return m

## Flames, as the game draws them: soft sprites that face the camera and add their light. Rays are told of them apart.
func add_flames() -> void:
	var place := str(args.get("fire", "1.2,0.1")).split_floats(",")
	var at := Vector3(place[0], 0.1, place[1])
	var soft := Image.create(64, 64, true, Image.FORMAT_RGBA8)
	for y in 64:
		for x in 64:
			soft.set_pixel(x, y, Color.WHITE * maxf(1.0 - Vector2(x - 31.5, y - 31.5).length() / 32.0, 0.0))
	soft.generate_mipmaps()
	var texture := ImageTexture.create_from_image(soft)
	var sprites := PackedFloat32Array()
	for i in 3:
		var size := Vector2(0.3 - i * 0.07, 0.35 - i * 0.05)
		var middle := at + Vector3(i * 0.05, 0.3 + i * 0.25, 0.0)
		var color := Color(6.0, 2.0 + i, 0.4)
		var flame := MeshInstance3D.new()
		flame.mesh = QuadMesh.new()
		(flame.mesh as QuadMesh).size = size * 2.0
		flame.position = middle
		flame.material_override = shader_material("""
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;
uniform sampler2D soft;
uniform vec3 color;
void vertex() { MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]); }
void fragment() { vec3 t = texture(soft, UV).rgb; ALBEDO = color * t * t; }""")
		(flame.material_override as ShaderMaterial).set_shader_parameter("soft", texture)
		(flame.material_override as ShaderMaterial).set_shader_parameter("color", Vector3(color.r, color.g, color.b))
		flame.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(flame)
		sprites.append_array([middle.x, middle.y, middle.z, 0.0, size.x, size.y, 0.0, 0.0, 0.0, 0.0, 1.0, 1.0, color.r, color.g, color.b, 0.0, 0.0, 0.0, 0.0, 0.0])
	if not args.has("noglow"):
		RenderingServer.scenario_set_ray_traced_glow(get_world_3d().scenario, sprites, [texture.get_rid()])
	if not args.has("nolight"):
		var fire := OmniLight3D.new()
		fire.position = at + Vector3(0, 0.5, 0)
		fire.omni_range = 5.0
		fire.light_color = Color(1.0, 0.6, 0.3)
		fire.light_energy = 3.0
		add_child(fire)
		RenderingServer.light_set_ray_traced_shadow(fire.get_base(), true, 0.15)
	box(Vector3(0.5, 0.35, 0.5), Vector3(0.12, 0.7, 0.12), material(Color(0.8, 0.8, 0.8))) # Someone at the fire.
	box(Vector3(2.6, 1.7, -3.5), Vector3(2.2, 2.2, 0.1), material(Color(0.95, 0.95, 0.95), 1.0, 0.05)) # A mirror.
	# Never on screen, so only the mirror and the light that comes back tell of it.
	box(Vector3(0, 1.5, 9.0), Vector3(12, 4, 0.2), material(Color(0.9, 0.9, 0.9)))
	var behind := OmniLight3D.new()
	behind.position = Vector3(1.5, 1.5, 7.5)
	behind.omni_range = 5.0
	behind.light_color = Color(0.3, 1.0, 0.3)
	behind.light_energy = 2.0
	behind.layers = 0 # Only for rays: nothing on screen may turn green by it directly.
	add_child(behind)

func build() -> void:
	box(Vector3(0, -0.1, 0), Vector3(8, 0.2, 8), material(Color(0.7, 0.7, 0.7), 0.0, 0.9))
	box(Vector3(2.0, 0.01, 1.5), Vector3(3, 0.02, 3), material(Color(0.9, 0.9, 0.9), 1.0, 0.08)) # Polished metal.
	box(Vector3(-4, 1.5, 0), Vector3(0.2, 3, 8), material(Color(0.9, 0.1, 0.1)))
	box(Vector3(4, 1.5, 0), Vector3(0.2, 3, 8), material(Color(0.1, 0.2, 0.9)))
	box(Vector3(0, 1.5, -4), Vector3(8, 3, 0.2), material(Color(0.8, 0.8, 0.8)))
	box(Vector3(-1.2, 0.5, -1.5), Vector3(1, 1, 1), material(Color(0.9, 0.7, 0.2)))
	spinner = box(Vector3(1.6, 0.9, -0.6), Vector3(0.7, 0.7, 0.7), material(Color(0.2, 0.8, 0.4)))
	var glow := material(Color.BLACK)
	glow.emission_enabled = true
	glow.emission = Color(1.0, 0.5, 0.1)
	glow.emission_energy_multiplier = 4.0
	box(Vector3(3.2, 0.4, -2.8), Vector3(0.5, 0.8, 0.5), glow)

	# Leaves: a cut-out card between the sun and the floor.
	var card := StandardMaterial3D.new()
	card.albedo_texture = checks()
	card.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
	card.cull_mode = BaseMaterial3D.CULL_DISABLED
	var leaves := MeshInstance3D.new()
	leaves.mesh = QuadMesh.new()
	(leaves.mesh as QuadMesh).size = Vector2(1.6, 1.6)
	leaves.position = Vector3(-2.4, 1.2, 1.2)
	leaves.material_override = card
	add_child(leaves)

	# A pool that asks for its own reflection, as the game's water does.
	var pool := box(Vector3(-0.8, 0.02, 2.2), Vector3(1.6, 0.04, 1.2), shader_material("""
shader_type spatial;
render_mode unshaded;
varying vec3 world;
void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec3 up = vec3(0.0, 1.0, 0.0);
	vec3 way = reflect(normalize(world - CAMERA_POSITION_WORLD), up);
	vec3 seen = trace_light(world + up * 0.02, way, 100.0).rgb;
	float a = trace_light(world + up * 0.02, way, 100.0).a;
	ALBEDO = a < 0.0 ? vec3(1.0, 0.0, 1.0) : (a == 0.0 ? vec3(0.0, 0.2, 0.2) : seen);
	if (a >= 0.0) {
		ALBEDO += trace_glow(world + up * 0.02, way, 100.0);
	}
}"""))
	pool.name = "Pool"
	# The same pool drawn over the scene, as the game's water really is.
	box(Vector3(-2.6, 0.02, 2.4), Vector3(1.4, 0.04, 1.2), shader_material("""
shader_type spatial;
render_mode unshaded;
uniform sampler2D screen : hint_screen_texture;
varying vec3 world;
void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec3 up = vec3(0.0, 1.0, 0.0);
	vec4 seen = trace_light(world + up * 0.02, reflect(normalize(world - CAMERA_POSITION_WORLD), up), 100.0);
	vec3 below = texture(screen, SCREEN_UV).rgb;
	ALBEDO = seen.a < 0.0 ? vec3(1.0, 0.0, 1.0) : mix(below, seen.rgb, 0.8 * seen.a);
	ALPHA = 1.0;
}""")).name = "BlendedPool"
	# Two halves that have to look alike: one opaque, one a cut-out that is blended. Upright, and on the floor in metal.
	if not args.has("nohalves"):
		var cut := blended_cutout()
		box(Vector3(-0.5, 2.0, -3.0), Vector3(0.9, 0.9, 0.9), material(Color(0.8, 0.8, 0.8), 0.0, 0.9))
		box(Vector3(0.5, 2.0, -3.0), Vector3(0.9, 0.9, 0.9), cut)
		var metal := blended_cutout()
		metal.set_shader_parameter("rough", 0.08)
		metal.set_shader_parameter("metal", 1.0)
		metal.set_shader_parameter("color", Color(0.9, 0.9, 0.9))
		box(Vector3(2.0, 0.02, 3.3), Vector3(3, 0.02, 0.5), metal)
	# And a panel that shows the engine's occlusion and reflection for itself.
	box(Vector3(0.6, 0.02, 2.2), Vector3(0.8, 0.04, 1.2), shader_material("""
shader_type spatial;
void fragment() {
	float ao = screen_occlusion();
	vec4 r = screen_reflection();
	ROUGHNESS = 0.05;
	SPECULAR = 0.0;
	ALBEDO = vec3(0.0);
	EMISSION = UV.x < 0.5 ? (ao < 0.0 ? vec3(1.0, 0.0, 1.0) : vec3(ao)) : r.rgb + vec3(0.0, 0.0, 0.3) * (1.0 - r.a);
}"""))

	if args.has("flames"):
		add_flames()

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, 30, 0)
	sun.shadow_enabled = true
	sun.light_energy = 0.0 if args.has("flames") else 0.8 # A fire is for the night.
	add_child(sun)
	var lamp := OmniLight3D.new()
	lamp.position = Vector3(0.3, 2.2, -1.0)
	lamp.omni_range = 7.0
	lamp.light_energy = 0.0 if args.has("flames") else 2.5
	lamp.light_size = 0.1
	lamp.shadow_enabled = true
	lamp.name = "Lamp"
	add_child(lamp)
	var spot := SpotLight3D.new()
	spot.position = Vector3(2.8, 2.8, 2.5)
	spot.look_at_from_position(spot.position, Vector3(1.6, 0.6, -0.6))
	spot.spot_range = 8.0
	spot.light_energy = 0.0 if args.has("flames") else 4.0
	spot.shadow_enabled = true
	add_child(spot)

	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0.35, 0.5, 0.7)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color.WHITE
	env.ambient_light_energy = 0.25
	if args.has("flames"):
		env.background_color *= 0.05
		env.ambient_light_energy = 0.03
	var world := WorldEnvironment.new()
	world.environment = env
	add_child(world)
	camera.look_at_from_position(Vector3(0.4, 2.6, 5.6), Vector3(0, 0.6, 0))
	add_child(camera)

func set_effects(keys: Array) -> void:
	var quality := int(args.get("quality", "2"))
	for key: String in EFFECTS["all"]:
		var on := key in keys
		ProjectSettings.set_setting(RT + key, (quality if on else 0) if key.ends_with("quality") else on)
	ProjectSettings.set_setting(SUN, 2 if "leaf_shadows" in keys else 0)

func _ready() -> void:
	for a in OS.get_cmdline_user_args():
		var p := a.split("=")
		args[p[0]] = p[1] if p.size() > 1 else "1"
	build()
	if args.has("noatlas"):
		get_viewport().positional_shadow_atlas_size = 0
	var names: PackedStringArray = str(args.get("only", ",".join(EFFECTS.keys()))).split(",")
	var frames := int(args.get("frames", "24"))
	print("status: ", ProjectSettings.get_setting(RT + "status", "missing"))
	for n in names:
		set_effects(EFFECTS[n])
		var start := Time.get_ticks_msec()
		for i in frames:
			if args.has("move"):
				camera.position.x = 0.4 + sin(i * 0.2) * 0.5
				spinner.rotation.y = i * 0.1
			await get_tree().process_frame
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png(str(args.get("out", "user://")) + n + ".png")
		print(n, ": ", (Time.get_ticks_msec() - start) / frames, " ms a frame, status ", ProjectSettings.get_setting(RT + "status", "missing"))
	get_tree().quit()
