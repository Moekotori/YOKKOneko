extends SceneTree
## Compare GPU repeats against individual UV-clamped sprites on an actual
## paused 7K preview. Only the transparent outer border differs in the input.

func _initialize() -> void:
	_run.call_deferred()

func _skin(reverse: bool, seamless: bool) -> String:
	var folder := ProjectSettings.globalize_path("user://hold_%d_%d" % [int(reverse), int(seamless)])
	DirAccess.make_dir_recursive_absolute(folder)
	var ini := FileAccess.open(folder + "/skin.ini", FileAccess.WRITE)
	ini.store_string("[General]\nName: Tiled %s\n[Mania]\nKeys: 7\nUpsideDown: %d\n" % [folder.get_file(), int(reverse)])
	ini.store_line("ColumnWidth: 48,48,48,48,48,48,48")
	for i in 7:
		ini.store_line("NoteImage%d: head\nNoteImage%dL: body\nNoteBodyStyle%d: %d" % [i, i, i, 1 + i % 4])
	ini.store_line("NoteImage1H: clear\nNoteImage1T: cap")
	ini.close()
	var cap := Image.create(64, 64, false, Image.FORMAT_RGBA8)
	cap.fill(Color.TRANSPARENT)
	cap.save_png(folder + "/clear.png")
	cap.fill(Color.RED)
	cap.fill_rect(Rect2i(0, 32, 64, 32), Color.GREEN)
	cap.save_png(folder + "/cap.png")
	var head := Image.create(64, 12, false, Image.FORMAT_RGBA8)
	head.fill(Color.WHITE)
	head.save_png(folder + "/head.png")
	var body := Image.create(64, 6, false, Image.FORMAT_RGBA8)
	body.fill_rect(Rect2i(4, 0, 56, 6), Color(0.1, 0.5, 1, 0.8))
	body.fill_rect(Rect2i(4, 2, 56, 1), Color(1, 0.2, 0.4, 0.8))
	if not seamless:
		body.set_pixel(0, 0, Color(1, 0, 0, 0))
	body.save_png(folder + "/body.png")
	return folder

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Use a temporary APPDATA matching NEKO_ISOLATED_LIBRARY")
		quit(1)
		return
	var view := SubViewport.new()
	view.size = Vector2i(720, 480)
	view.transparent_bg = true
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(view)
	var preview := preload("res://pages/skins/SkinPreview.cs").new()
	preview.size = view.size
	preview.PauseDemo(true)
	view.add_child(preview)
	var library := preload("res://app/SkinLibrary.cs").new()
	library.Preview = preview
	root.add_child(library)
	var tilt := 65 if "--tilt" in OS.get_cmdline_user_args() else 0
	for reverse in [false, true]:
		var reference: Image
		for seamless in [false, true]:
			library.ImportSkin(_skin(reverse, seamless), "")
			var error: String = await library.Finished
			if not error.is_empty():
				push_error(error)
				quit(1)
				return
			preview.SetLayout(0, 0, true, false, 0, tilt)
			await RenderingServer.frame_post_draw
			var image := view.get_texture().get_image()
			# Second lane has 4.8 px left. The cap crosses the transparent head's
			# centre at y=378. Mask the overlap without stretching either band.
			if not tilt:
				var upper := image.get_pixel(264, 479 - 368 if reverse else 368)
				var lower := image.get_pixel(264, 479 - 375 if reverse else 375)
				var masked := image.get_pixel(264, 479 - 384 if reverse else 384)
				if upper.r < .9 or lower.g < .9 or masked.g > .8:
					push_error("Short LN cap crop, reverse=%s %s %s %s" % [reverse, upper, lower, masked])
					quit(1)
					return
			if tilt:
				var far := 478 if reverse else 1
				# The far end is 35% of 336px. Test inside and outside its left edge.
				if image.get_pixel(310, far).a < .5 or image.get_pixel(280, far).a > .1 or image.get_pixel(230, 479 - far).a < .5:
					push_error("Incorrect projected width or scroll direction")
					quit(1)
					return
			if not seamless:
				reference = image
				continue
			var colored := 0
			var mismatches := 0
			for y in 480:
				for x in range(0, 720, 5):
					var pixel := image.get_pixel(x, y)
					colored += int(pixel.b > 0.7 and pixel.r < 0.2)
					var d := pixel - reference.get_pixel(x, y)
					mismatches += int(maxf(absf(d.r), maxf(absf(d.g), absf(d.b))) > 2.0 / 255)
			print("7K tiled bodies, reverse=", reverse, " colored=", colored, " differences=", mismatches)
			if colored < 100 or mismatches != 0:
				quit(1)
				return
		if tilt:
			preview.SetLayout(0, 0, true, false, 0, 0)
			await process_frame
			await RenderingServer.frame_post_draw
			if preview.has_node("LaneBuffer") or not preview.has_node("Lanes"):
				push_error("Returning to straight lanes must release the perspective buffer")
				quit(1)
				return
	quit()
