extends "res://main.gd"
# Moves the camera past a mirror, polished metal and a pool and says how far each effect's picture is, while moving, from
# the picture it settles to at the same place.
# User args: out=PREFIX  steps=N  speed=METRES PER FRAME  rough=0..1 (of the metal floor)  only=NAME,NAME

func difference(a: Image, b: Image, area: Rect2i) -> float:
	var total := 0.0
	for y in range(area.position.y, area.end.y, 2):
		for x in range(area.position.x, area.end.x, 2):
			var one := a.get_pixel(x, y)
			var two := b.get_pixel(x, y)
			total += (one.r - two.r) ** 2 + (one.g - two.g) ** 2 + (one.b - two.b) ** 2
	return sqrt(total / (area.get_area() / 4 * 3)) * 255.0

func picture() -> Image:
	await RenderingServer.frame_post_draw
	return get_viewport().get_texture().get_image()

func place(at: float) -> void:
	camera.look_at_from_position(Vector3(at, 2.6, 5.6), Vector3(1.4, 0.2, 0.6))

func _ready() -> void:
	for a in OS.get_cmdline_user_args():
		var p := a.split("=")
		args[p[0]] = p[1] if p.size() > 1 else "1"
	build()
	box(Vector3(2.0, 0.015, 1.5), Vector3(3, 0.02, 3), material(Color(0.9, 0.9, 0.9), 1.0, float(args.get("rough", "0.08"))))
	var steps := int(args.get("steps", "24"))
	var speed := float(args.get("speed", "0.04"))
	for n: String in str(args.get("only", "reflections,ao,bounce")).split(","):
		set_effects(EFFECTS[n])
		var errors := PackedStringArray()
		for way: float in [1.0, -1.0]:
			for i in steps:
				place((i - steps + 1) * speed * way + 0.6)
				await RenderingServer.frame_post_draw
			var moving := get_viewport().get_texture().get_image()
			for i in 40:
				await get_tree().process_frame
			var settled := await picture()
			var size := moving.get_size()
			errors.append("%.2f" % difference(moving, settled, Rect2i(size.x * 4 / 10, size.y * 45 / 100, size.x * 5 / 10, size.y * 5 / 10)))
			if args.has("out"):
				moving.save_png("%s%s%d_moving.png" % [args["out"], n, way])
				settled.save_png("%s%s%d_settled.png" % [args["out"], n, way])
		print("%-12s moving %s of 255 from settled" % [n, " and ".join(errors)])
	get_tree().quit()
