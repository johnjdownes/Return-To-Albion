extends Node3D
# A compositor effect after upscaling, in every scaling mode: it paints the top quarter green, at the size it is shown.
func _ready():
	var failed := false
	var cam := Camera3D.new(); add_child(cam); cam.position.z = 3; cam.compositor = Compositor.new()
	var e = load("res://late.gd").new(); e.effect_callback_type = 5; cam.compositor.compositor_effects = [e]
	var m := MeshInstance3D.new(); m.mesh = BoxMesh.new(); add_child(m); add_child(DirectionalLight3D.new())
	for mode in [0, 1, 2]:
		for scale in [1.0, 0.5]:
			for taa in [false, true]:
				print("mode %d scale %s taa %s" % [mode, scale, taa]); get_viewport().scaling_3d_mode = mode; get_viewport().scaling_3d_scale = scale; get_viewport().use_taa = taa
				for i in 8: await get_tree().process_frame
				await RenderingServer.frame_post_draw
				var img := get_viewport().get_texture().get_image()
				var rows := 0
				for y in img.get_height(): rows += 1 if img.get_pixel(320, y).g > 0.95 and img.get_pixel(320, y).r < 0.05 else 0
				print("  green rows ", rows, " of ", img.get_height())
				failed = failed or absi(rows - img.get_height() / 4) > 1
	get_tree().quit(1 if failed else 0)
