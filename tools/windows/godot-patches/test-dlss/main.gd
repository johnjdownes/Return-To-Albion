extends Node3D
# User args: mode=N scaling mode, scale=F, fg=N, taa=1, steps=1 walk through the changes a player can make
var args := {}
var cam := Camera3D.new()
var t := 0.0
var sl: Object
func frames(n: int) -> void:
	for i in n:
		await RenderingServer.frame_post_draw
func say(what: String) -> void:
	print("%s: dlss=%s [%s] fg=%s" % [what, sl.get_status() if sl else "?", get_viewport().scaling_3d_mode, sl.get_frame_generation_status() if sl else "?"])
func shot(what: String) -> void:
	get_viewport().get_texture().get_image().save_png("user://%s%s.png" % [args.get("out", "d"), what])
func _ready() -> void:
	get_viewport().gui_embed_subwindows = false
	for a in OS.get_cmdline_user_args():
		var p := a.split("=")
		args[p[0]] = p[1] if p.size() > 1 else "1"
	if Engine.has_singleton("Streamline"):
		sl = Engine.get_singleton("Streamline")
	for i in 40:
		var m := MeshInstance3D.new()
		m.mesh = BoxMesh.new()
		m.position = Vector3(i % 8 - 4, 0.3 * (i % 3), -1.2 * (i / 8))
		m.scale = Vector3.ONE * 0.6
		var mat := StandardMaterial3D.new()
		mat.albedo_color = Color.from_hsv(i / 40.0, 0.7, 0.9)
		m.material_override = mat
		add_child(m)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-40, 30, 0)
	add_child(sun)
	add_child(cam)
	for layer in [0, 5]:
		var c := CanvasLayer.new()
		c.layer = layer
		var l := Label.new()
		l.text = "layer %d" % layer
		l.position = Vector2(20, 20 + layer * 10)
		c.add_child(l)
		add_child(c)
	if sl:
		sl.set_hud_layer(5)
	get_viewport().scaling_3d_scale = float(args.get("scale", "1"))
	get_viewport().scaling_3d_mode = int(args.get("mode", "0")) as Viewport.Scaling3DMode
	get_viewport().use_taa = args.has("taa")
	if args.has("fg"):
		sl.set_generated_frames(int(args.fg))
	await frames(60)
	say("start")
	print("max ", sl.get_frame_generation_max(), " shown ", sl.get_displayed_frames(), " drawn ", Engine.get_frames_drawn())
	shot("0")
	if args.has("steps"):
		sl.set_generated_frames(1); await frames(30); say("2x")
		sl.set_generated_frames(3); await frames(10); say("4x")
		var shown: int = sl.get_displayed_frames(); var drawn := Engine.get_frames_drawn()
		await frames(20); print("shown per drawn ", (sl.get_displayed_frames() - shown) / float(Engine.get_frames_drawn() - drawn))
		sl.set_frame_generation_paused(true); await frames(5); say("paused")
		sl.set_frame_generation_paused(false); await frames(5); say("resumed")
		cam.current = false; remove_child(cam); await frames(5); say("no 3D")
		add_child(cam); cam.current = true; await frames(5); say("3D again")
		RenderingServer.call("viewport_drop_temporal_history", get_viewport().get_viewport_rid()); await frames(3)
		get_window().size = Vector2i(800, 500); await frames(25); say("resized"); shot("1")
		for m in [2, 6, 0]:
			get_viewport().scaling_3d_mode = m as Viewport.Scaling3DMode
			await frames(15); say("mode %d" % m)
		for s in [0.6, 0.55, 0.7, 0.65, 0.6, 0.55]:
			get_viewport().scaling_3d_mode = 6 as Viewport.Scaling3DMode
			get_viewport().scaling_3d_scale = s; await frames(6)
		say("many sizes")
		RenderingServer.force_draw(); await frames(3); say("forced draw")
		DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_ENABLED); await frames(20); say("vsync")
		DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED); await frames(20); say("vsync off")
		var w := Window.new(); w.size = Vector2i(200, 100); add_child(w); w.show(); await frames(20); say("second window")
		w.queue_free(); await frames(25); say("second window closed")
		sl.set_generated_frames(0); await frames(10); say("off"); shot("2")
	print("done")
	get_tree().quit()
func _process(delta: float) -> void:
	t += 0.016
	if cam.is_inside_tree():
		cam.look_at_from_position(Vector3(sin(t) * 2.0, 2.5, 5.0 + cos(t * 1.7) * 0.5), Vector3(0, 0.2, -1))
