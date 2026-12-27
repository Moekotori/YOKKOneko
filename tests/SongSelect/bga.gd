extends SceneTree
## Silent Windows pixel check. NEKO_STORY_MOVIE uses the same red/blue clip as storyboard.gd.
const DeckChoice := preload("res://../tests/Skins/deck_choice.gd")

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var clip := OS.get_environment("NEKO_STORY_MOVIE")
	if not OS.has_environment("NEKO_ISOLATED_ROUND") or not FileAccess.file_exists(clip):
		printerr("Isolate APPDATA and set NEKO_ISOLATED_ROUND and NEKO_STORY_MOVIE")
		quit(1)
		return
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var folder := OS.get_user_data_dir().path_join("bga")
	DirAccess.make_dir_recursive_absolute(folder)
	DirAccess.copy_absolute(clip, folder.path_join("poor." + clip.get_extension()))
	var pcm := PackedByteArray()
	pcm.resize(64000)
	var sample := AudioStreamWAV.new()
	sample.format = AudioStreamWAV.FORMAT_16_BITS
	sample.mix_rate = 8000
	sample.data = pcm
	sample.save_to_wav(folder.path_join("quiet.wav"))
	var sheet := Image.create(512, 512, false, Image.FORMAT_RGBA8)
	sheet.fill(Color.BLACK)
	sheet.fill_rect(Rect2i(0, 0, 256, 256), Color.BLUE)
	sheet.fill_rect(Rect2i(320, 64, 128, 128), Color.RED)
	sheet.fill_rect(Rect2i(256, 256, 64, 64), Color.GREEN)
	sheet.save_png(folder.path_join("sheet.png"))
	# Two indexed 1x1 frames. Red for 150 ms, then green, repeated.
	var gif := FileAccess.open(folder.path_join("signal.gif"), FileAccess.WRITE)
	gif.store_buffer("47494638396101000100800000ff000000ff0021ff0b4e45545343415045322e30030100000021f904000f0000002c000000000100010000020244010021f904000f0000002c00000000010001000002024c01003b".hex_decode())
	gif.close()
	var path := folder.path_join("layers.bme")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("""#TITLE Layers
#BPM 120
#WAV01 quiet.wav
#BMP00 poor.mpg
#BMP01 sheet.bmp
#BGA02 01 0 0 256 256 0 0
#@BGA03 01 256 0 256 256 0 0
#BGA04 01 256 256 320 320 96 96
#BMP05 poor.mpg
#BMP06 signal.gif
#SWBGA01 200:0:11:1:255,0,0,0 02
#000A5:01
#00001:01
#00004:02000005
#00007:0300FF04
#0000A:0400FF00
#0000D:80
#00011:00010000
#00104:06
#00107:FF
#00119:0001
""")
	file.close()
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	await app._enter_play(path)
	var page := app.get_node("Play")
	var picker := page.get_node("Select")
	var limit := Time.get_ticks_msec() + 7000
	while (picker._chart.is_empty() or picker._busy()) and Time.get_ticks_msec() < limit:
		await process_frame
	if picker._chart.is_empty():
		printerr("BMS fixture unavailable")
		quit(1)
		return
	var floating := OS.get_environment("NEKO_DECK_THEME") == "aerial"
	if floating and not await DeckChoice.apply(page, 2, "aerial", limit):
		printerr("Could not activate aerial")
		quit(1)
		return
	page.visuals.set_gameplay(true, 0)
	page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	page._begin(picker._chart.index, picker._chart)
	var stage: ColorRect = page.get_node("BgaBackdrop")
	var back: TextureRect = page.get_node("Movie")
	var layer: TextureRect = page.get_node("LayerMovie")
	var second: TextureRect = page.get_node("Layer2Movie")
	var key: TextureRect = page.get_node("KeyAnimation")
	var touch := InputEventScreenTouch.new()
	var field := page.get_node("Field")
	var poor: TextureRect = page.get_node("PoorMovie")
	var checks := 0
	while Time.get_ticks_msec() < limit and page._state not in ["error", "results"]:
		await process_frame
		if page._state != "playing" or not stage.visible:
			continue
		if floating and (poor.visible or back.visible):
			var base := poor if poor.visible else back
			if not stage.get_rect().is_equal_approx(Rect2(base.position, base.size * base.scale)):
				printerr("Matte extends beyond the picture at step ", checks)
				break
		if checks == 0 and back.visible and layer.visible and second.visible:
			await RenderingServer.frame_post_draw
			var frame := root.get_texture().get_image()
			if OS.has_environment("NEKO_BGA_CAPTURE"):
				frame.save_png(OS.get_environment("NEKO_BGA_CAPTURE"))
			var blue := _pixel(frame, stage, -96, 0)
			var red := _pixel(frame, stage, -48, 0)
			var mix := _pixel(frame, stage, 0, 0)
			print("BGA ", frame.get_size(), " ", stage.get_rect(), " layers ", blue, red, mix)
			if not page.get_node("Storyboard").InsetBga or frame.get_size() != Vector2i(2560, 1440):
				break
			for widget in ["Score", "Accuracy", "Ceiling", "PlayArea"]:
				if field.HudBounds(widget).intersects(stage.get_rect()):
					printerr(widget, " overlaps BGA")
					quit(1)
					return
			if blue.b < .95 or red.r < .95 or absf(mix.r - .5) > .03 or absf(mix.g - .5) > .03 or mix.b > .05:
				break
			# Re-activate at the same chart time to exercise unchanged, cached planes.
			var board := page.get_node("Storyboard")
			var model := page.get_node("Round")
			board.Activate(model, 1.0, field)
			if stage.visible or back.visible or layer.visible or second.visible or board.Drawn != 0:
				printerr("Fully dimmed BGA still visible")
				break
			board.Activate(model, 0.0, field)
			if not (stage.visible and back.visible and layer.visible and second.visible):
				printerr("BGA layers did not return after dimming")
				break
			checks += 1
		elif checks == 1 and poor.visible:
			await RenderingServer.frame_post_draw
			var frame := root.get_texture().get_image()
			var top := _pixel(frame, stage, 0, -40)
			var bottom := _pixel(frame, stage, 0, 40)
			print("BGA POOR ", top, bottom)
			if top.r < .9 or bottom.b < .9 or back.visible or layer.visible or second.visible:
				break
			checks += 1
		elif checks == 2 and back.visible and not layer.visible and not second.visible and not poor.visible:
			await RenderingServer.frame_post_draw
			if _pixel(root.get_texture().get_image(), stage, 0, 0).b < .95:
				break
			checks += 1
		elif checks == 3 and back.visible and layer.visible and not poor.visible:
			await RenderingServer.frame_post_draw
			var frame := root.get_texture().get_image()
			var top := _pixel(frame, stage, 0, -40)
			var middle := _pixel(frame, stage, 0, 0)
			var bottom := _pixel(frame, stage, 0, 40)
			print("BGA 04 video with 07 image ", top, middle, bottom)
			if top.r > .9 and middle.g > .95 and bottom.b > .9:
				checks += 1
			else:
				break
		elif checks in [4, 5] and back.visible and not layer.visible and not poor.visible:
			await RenderingServer.frame_post_draw
			var color := _pixel(root.get_texture().get_image(), stage, 0, 0)
			if checks == 4 and color.r > .95 and color.g < .05:
				checks += 1
			elif checks == 5 and color.g > .95 and color.r < .05:
				checks += 1
				var area: Rect2 = field.HudBounds("PlayArea")
				touch.pressed = true
				touch.position = field.get_global_transform_with_canvas() * (area.position + area.size * Vector2(.07, .55))
				root.push_input(touch, true)
				if not field.LanePressed(0):
					printerr("First lane did not receive touch at ", touch.position, " on ", area)
					break
		elif checks == 6 and key.visible:
			await RenderingServer.frame_post_draw
			var center := _pixel(root.get_texture().get_image(), stage, 0, 0)
			if center.b < .95:
				printerr("SWBGA did not cover the centre ", center, " on ", stage.get_rect())
				break
			checks += 1
			touch.pressed = false
			root.push_input(touch, true)
		elif checks == 7 and not key.visible and back.visible:
			checks += 1
			break
	if page._state == "playing":
		page.get_node("Round").Leave()
		while page._state != "select" and Time.get_ticks_msec() < limit:
			await process_frame
	var ok: bool = checks == 8 and page._state == "select" and not stage.visible
	for view: TextureRect in [page.get_node("Underlay"), back, layer, second, key, poor]:
		ok = ok and not view.visible and view.texture == null
	print("BGA pixel checks ", checks, "/8, exit ", ok)
	quit(0 if ok else 1)

func _pixel(frame: Image, stage: ColorRect, x: float, y: float) -> Color:
	var local := stage.size / 2 + Vector2(x, y) * minf(stage.size.x, stage.size.y) / 256
	return frame.get_pixelv(Vector2i(root.get_final_transform() * stage.get_global_transform_with_canvas() * local))
