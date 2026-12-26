extends "res://main.gd"
# Changes the quality of each effect while the scene runs, as a settings menu does, and checks that the picture ends up
# like one that had that quality from the start.
# User args: out=PREFIX  frames=N

const STEPS: Dictionary[String, Array] = {
	"reflections": ["reflections/quality"],
	"bounce": ["bounced_light/quality"],
	"ao": ["ambient_occlusion/quality"],
	"lamps": ["lamp_shadows/quality"],
}

func put(key: String, quality: int) -> void:
	ProjectSettings.set_setting(RT + key, quality)

func picture(frames: int) -> Image:
	for i in frames:
		await get_tree().process_frame
	await RenderingServer.frame_post_draw
	return get_viewport().get_texture().get_image()

## Another size and back makes the engine throw away the images it keeps for the viewport.
func start_over(key: String, quality: int) -> void:
	put(key, 0)
	get_viewport().scaling_3d_scale = 0.5
	await picture(2)
	put(key, quality)
	get_viewport().scaling_3d_scale = 1.0

func difference(a: Image, b: Image) -> float:
	var total := 0.0
	for y in range(0, a.get_height(), 4):
		for x in range(0, a.get_width(), 4):
			var one := a.get_pixel(x, y)
			var two := b.get_pixel(x, y)
			total += absf(one.r - two.r) + absf(one.g - two.g) + absf(one.b - two.b)
	return total / (a.get_width() * a.get_height() / 16 * 3) * 255.0

func _ready() -> void:
	for a in OS.get_cmdline_user_args():
		var p := a.split("=")
		args[p[0]] = p[1] if p.size() > 1 else "1"
	build()
	set_effects([])
	var frames := int(args.get("frames", "14"))
	var failed := 0
	for step in STEPS:
		var key: String = STEPS[step][0]
		for to: int in [2, 1]:
			var from := 3 - to
			await start_over(key, to)
			var wanted := await picture(frames)
			await start_over(key, from)
			await picture(frames)
			put(key, to)
			var switched := await picture(frames)
			var off := difference(wanted, switched)
			var good := off < 1.5
			failed += 0 if good else 1
			print("%s %s: from %d to %d, %.2f of 255 away" % ["ok  " if good else "FAIL", step, from, to, off])
			if args.has("out") and not good:
				wanted.save_png("%s%s_%d_wanted.png" % [args["out"], step, to])
				switched.save_png("%s%s_%d_switched.png" % [args["out"], step, to])
		put(key, 0)
	print("%d failed" % failed)
	get_tree().quit(1 if failed else 0)
