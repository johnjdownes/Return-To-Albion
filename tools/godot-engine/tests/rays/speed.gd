extends "res://main.gd"
# Times each ray tracing effect in a night scene with fires, a mirror, polished metal, leaves and cut-outs, and says how
# far a single frame is from a picture averaged over many. Prints a line for each effect.
# User args: out=PREFIX (saves the last picture)  frames=N (compared)  timed=N (0 for no times)  settle=N  quality=1..3  only=NAME,NAME

func _ready() -> void:
	for a in OS.get_cmdline_user_args():
		var p := a.split("=")
		args[p[0]] = p[1] if p.size() > 1 else "1"
	args["flames"] = "1"
	build()
	var frames := int(args.get("frames", "16"))
	var names: PackedStringArray = str(args.get("only", "off,ao,lamps,reflections,bounce,shader,all")).split(",")
	var timed := int(args.get("timed", "6"))
	var quickest: Dictionary[String, float] = {}
	var memory: Dictionary[String, float] = {}
	# In turns, and the quickest counts, as something else may be using the machine.
	for turn in 4 if timed else 0:
		for n in names:
			set_effects(EFFECTS[n])
			for i in 3:
				await RenderingServer.frame_post_draw
			var start := Time.get_ticks_usec()
			for i in timed:
				await RenderingServer.frame_post_draw
			var each := (Time.get_ticks_usec() - start) / 1000.0 / timed
			quickest[n] = minf(quickest.get(n, INF), each)
	for n in names:
		# Another size and back makes the engine let go of what the effects before this one kept.
		set_effects(EFFECTS[n])
		get_viewport().scaling_3d_scale = 0.5
		await RenderingServer.frame_post_draw
		get_viewport().scaling_3d_scale = 1.0
		for i in 4:
			await RenderingServer.frame_post_draw
		memory[n] = RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TEXTURE_MEM_USED)
	var pixels := get_viewport().get_visible_rect().get_area()
	for n in names:
		print("%-12s %7.1f ms %6.0f bytes of images a pixel" % [n, quickest.get(n, 0.0), memory[n] / pixels])
	for n in names if frames else PackedStringArray():
		set_effects(EFFECTS[n])
		for i in int(args.get("settle", "6")):
			await get_tree().process_frame
		var total := PackedFloat32Array()
		var last: PackedByteArray
		var size: Vector2i
		var pictures: Array[PackedByteArray] = []
		for i in frames:
			await RenderingServer.frame_post_draw
			var image := get_viewport().get_texture().get_image()
			image.convert(Image.FORMAT_RGB8)
			size = image.get_size()
			last = image.get_data()
			pictures.append(last)
		total.resize(last.size() / 3)
		var error := 0.0
		# Every third number is enough to tell, and keeps this script from taking longer than the drawing.
		for i in total.size():
			var at := i * 3 + i % 3
			var sum := 0.0
			var squares := 0.0
			for picture in pictures:
				var value := float(picture[at])
				sum += value
				squares += value * value
			error += maxf(squares / frames - (sum / frames) * (sum / frames), 0.0)
		print("%-12s flicker %.3f of 255" % [n, sqrt(error / total.size())])
		if args.has("out"):
			Image.create_from_data(size.x, size.y, false, Image.FORMAT_RGB8, last).save_png(str(args["out"]) + n + ".png")
	get_tree().quit()
