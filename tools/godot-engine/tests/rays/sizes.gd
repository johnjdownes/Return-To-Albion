extends "res://main.gd"
# Draws the scene in many sizes, render scales and shapes, with every ray tracing effect, and checks that each looks like
# the same picture drawn at the usual size, right up to its edges, and that changing the size while it runs ends up the
# same as starting with it.
# User args: only=sizes,scales,resize,large  quality=1..3  out=PREFIX  effects=NAME

var view := SubViewport.new()
var failed := 0
var usual: Dictionary[Vector2i, Image] = {}

func picture(frames: int) -> Image:
	for i in frames:
		await RenderingServer.frame_post_draw
	return view.get_texture().get_image()

## Average and worst difference of the two pictures' light in tiles of 1/16 of the height, as of 255.
func difference(a: Image, b: Image) -> Vector2:
	var tiles := Vector2i(maxi(1, 16 * a.get_width() / a.get_height()), 16)
	var small: Array[Image] = []
	for image: Image in [a, b]:
		var copy := image.duplicate() as Image
		copy.convert(Image.FORMAT_RGBF)
		copy.resize(tiles.x * 32, tiles.y * 32, Image.INTERPOLATE_NEAREST)
		for i in 5:
			copy.shrink_x2() # An even average, which resizing in one step is not.
		small.append(copy)
	var total := 0.0
	var worst := 0.0
	for y in tiles.y:
		for x in tiles.x:
			var one := small[0].get_pixel(x, y)
			var two := small[1].get_pixel(x, y)
			var off := (absf(one.r - two.r) + absf(one.g - two.g) + absf(one.b - two.b)) / 3.0 * 255.0
			total += off
			worst = maxf(worst, off)
	return Vector2(total / (tiles.x * tiles.y), worst)

func report(what: String, off: Vector2, most: Vector2) -> void:
	var good := off.x <= most.x and off.y <= most.y
	failed += 0 if good else 1
	print("%s %-44s %.2f of 255 away, %.2f at worst" % ["ok  " if good else "FAIL", what, off.x, off.y])

func start(size: Vector2i, scale := 1.0, mode := Viewport.SCALING_3D_MODE_BILINEAR) -> void:
	# Another size first makes the engine forget everything it kept.
	view.size = Vector2i(64, 64)
	view.scaling_3d_scale = 1.0
	view.scaling_3d_mode = Viewport.SCALING_3D_MODE_BILINEAR
	await picture(2)
	view.size = size
	view.scaling_3d_mode = mode
	view.scaling_3d_scale = scale

## The same shape at the usual size.
func wanted(size: Vector2i) -> Image:
	var like := Vector2i(roundi(480.0 * size.x / size.y), 480)
	if not usual.has(like):
		await start(like)
		usual[like] = await picture(20)
	return usual[like]

func _ready() -> void:
	for a in OS.get_cmdline_user_args():
		var p := a.split("=")
		args[p[0]] = p[1] if p.size() > 1 else "1"
	build()
	set_effects(EFFECTS[args.get("effects", "all")])
	get_viewport().disable_3d = true
	remove_child(camera)
	view.world_3d = get_viewport().world_3d
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	add_child(view)
	view.add_child(camera)
	camera.make_current()
	var only: PackedStringArray = str(args.get("only", "sizes,scales,resize")).split(",")
	if only.has("sizes"):
		for size: Vector2i in [Vector2i(1, 1), Vector2i(2, 3), Vector2i(9, 7)]:
			await start(size)
			await picture(4)
			print("ok   %d x %d is drawn" % [size.x, size.y])
		for size: Vector2i in [Vector2i(321, 201), Vector2i(427, 240), Vector2i(683, 384), Vector2i(853, 479), Vector2i(1280, 720), Vector2i(1147, 480), Vector2i(1280, 360), Vector2i(270, 480)]:
			var like := await wanted(size)
			await start(size)
			var got := await picture(20)
			if args.has("out"):
				got.save_png("%s%dx%d.png" % [args["out"], size.x, size.y])
			report("%d x %d" % [size.x, size.y], difference(got, like), Vector2(1.5, 12.0))
	if only.has("scales"):
		var size := Vector2i(960, 540)
		var like := await wanted(size)
		for mode: Array in [["bilinear", Viewport.SCALING_3D_MODE_BILINEAR], ["fsr", Viewport.SCALING_3D_MODE_FSR], ["fsr2", Viewport.SCALING_3D_MODE_FSR2]]:
			for scale: float in [1.0 / 3.0, 0.5, 0.667]:
				await start(size, scale, mode[1])
				var got := await picture(24)
				if args.has("out"):
					got.save_png("%s%s%d.png" % [args["out"], mode[0], scale * 100])
				report("%s at %d %%" % [mode[0], roundi(scale * 100)], difference(got, like), Vector2(2.0, 14.0 if scale > 0.4 else 20.0))
	if only.has("resize"):
		var sizes: Array[Vector2i] = [Vector2i(640, 360), Vector2i(961, 541), Vector2i(500, 480), Vector2i(640, 360)]
		var fresh: Array[Image] = []
		for size in sizes:
			await start(size)
			fresh.append(await picture(20))
		await start(sizes[0])
		await picture(6)
		for i in range(1, sizes.size()):
			view.size = sizes[i]
			report("resized to %d x %d, first frame" % [sizes[i].x, sizes[i].y], difference(await picture(1), fresh[i]), Vector2(3.0, 25.0))
			report("resized to %d x %d, settled" % [sizes[i].x, sizes[i].y], difference(await picture(20), fresh[i]), Vector2(0.5, 3.0))
		# As dynamic resolution does.
		for scale: float in [0.7, 0.71, 0.9, 0.5, 1.0]:
			view.scaling_3d_scale = scale
			report("render scale changed to %d %%" % roundi(scale * 100), difference(await picture(1), fresh[0]), Vector2(3.0, 25.0))
		report("render scale back at 100 %, settled", difference(await picture(20), fresh[0]), Vector2(0.5, 3.0))
	if only.has("large"):
		for size: Vector2i in [Vector2i(2560, 1440), Vector2i(3440, 1440), Vector2i(3840, 2160)]:
			var like := await wanted(size)
			await start(size)
			report("%d x %d" % [size.x, size.y], difference(await picture(8), like), Vector2(1.5, 12.0))
	print("%d failed" % failed)
	get_tree().quit(1 if failed else 0)
