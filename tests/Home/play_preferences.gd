extends SceneTree
## Exercise the shared drawer with an isolated play-tuning.cfg.
const Tuning := preload("res://app/play_tuning.gd")
const Modes := preload("res://app/frame_pacing.gd").Mode
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _capture(label: String) -> void:
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://" + label + ".png")

func _run() -> void:
	if OS.get_environment("NEKO_ISOLATED_ROUND") != "1":
		printerr("Use temporary APPDATA and NEKO_ISOLATED_ROUND=1")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var saved := Tuning.new()
	saved.write({"line": -23, "width": 125, "music": 65, "song": 18, "stars": Tuning.SUNNY}, "chart")
	var drawer := load("res://pages/settings/drawer.tscn").instantiate() as Control
	var eq: Array[Vector3i] = []
	drawer.equalizer_changed.connect(func(bass: int, mid: int, treble: int):
		eq.append(Vector3i(bass, mid, treble)))
	drawer.hide()
	drawer.tuning = Tuning.new()
	root.add_child(drawer)
	drawer.open(0.55, false, false, true, 0.68, 0.68, 0.55)
	await process_frame
	var line: LineEdit = drawer.get_node("%HitLine/Value")
	_check(line.text == "-23" and drawer.get_node("%LaneWidth/Value").text == "125%", "load lane settings")
	_check(drawer.get_node("%PlayMusic/Slider").value == 65, "load gameplay mix")
	await _capture("audio")
	drawer.search.text = "EQ"
	drawer.list.refresh()
	await process_frame
	var bass: HSlider = drawer.get_node("%EqBass/Slider")
	var mid: LineEdit = drawer.get_node("%EqMid/Value")
	var treble: HSlider = drawer.get_node("%EqTreble/Slider")
	_check(bass.is_visible_in_tree() and mid.is_visible_in_tree() and treble.is_visible_in_tree()
			and not drawer.get_node("%PlayHits").visible, "search for EQ")
	bass.drag_started.emit()
	bass.value = 6
	_check(eq.back() == Vector3i(6, 0, 0) and Tuning.new().value("eq_bass") == 0, "preview before save")
	bass.drag_ended.emit(true)
	mid.grab_focus()
	mid.text = "-12"
	mid.release_focus()
	treble.value = 4
	_check(mid.text == "-12 dB" and eq.back() == Vector3i(6, -12, 4), "signed EQ and all three bands")
	await _capture("equalizer")
	drawer.get_node("%EqMid/Restore").pressed.emit()
	saved = Tuning.new()
	_check(eq.back() == Vector3i(6, 0, 4) and saved.value("eq_bass") == 6 and saved.value("eq_mid") == 0
			and saved.value("eq_treble") == 4, "restore one band and persist EQ")
	drawer.list.show_all()
	await process_frame
	var hits: HSlider = drawer.get_node("%PlayHits/Slider")
	hits.drag_started.emit()
	hits.value = 42
	_check(drawer.get_node("%PlayHits/Value").text == "42%" and drawer.tuning.value("hits") == 100,
			"drag updates the label before committing")
	hits.drag_ended.emit(true)
	_check(Tuning.new().value("hits") == 42, "drag saves on release")
	hits.value = 0
	var muted := Tuning.new()
	_check(muted.value("hits") == 0 and muted.unmuted_level("hits") == 42
			and muted.value("music") == 65, "remember hit sound level across reloads without changing music")
	hits.value = muted.unmuted_level("hits")
	drawer.list.navigate(1)
	await process_frame
	if not OS.has_feature("mobile"):
		var choice: OptionButton = drawer.get_node("%FrameMode")
		var custom: SpinBox = drawer.get_node("%CustomFPS")
		_check(Modes.CUSTOM == 6 and custom.max_value >= 1920, "old mode ID and high FPS range")
		choice.select(choice.get_item_index(Modes.CUSTOM))
		choice.item_selected.emit(choice.selected)
		custom.value = 365
		drawer.get_node("%Timing").button_pressed = true
		_check(custom.visible and choice.item_count == Modes.size(), "custom FPS input")
		saved = Tuning.new()
		_check(saved.value("custom_fps") == 365 and saved.value("frame_mode") == Modes.CUSTOM
				and saved.value("timing") == 1, "save FPS and stats")
		await _capture("display")
		custom.value = 1920
		choice.select(choice.get_item_index(Modes.UNLIMITED))
		choice.item_selected.emit(choice.selected)
		drawer.get_node("%FpsCounter").button_pressed = true
		saved = Tuning.new()
		_check(not custom.visible and saved.value("custom_fps") == 1920
			and saved.value("frame_mode") == Modes.UNLIMITED and saved.value("fps_counter") == 1,
			"unlimited and compact FPS counter persist independently of custom FPS")
		_check(not choice.text.contains("0 FPS") and not choice.text.contains("studio.fps_"), "translated unlimited")
		drawer.get_node("%FrameRow/Restore").pressed.emit()
		_check(not custom.visible and choice.get_selected_id() == Modes.AUTO and drawer.tuning.value("timing") == 1
			and drawer.tuning.value("fps_counter") == 1,
				"reset only the frame limit")
	drawer.list.navigate(2)
	await process_frame
	line.grab_focus()
	line.text = "-37"
	line.release_focus()
	_check(drawer.tuning.value("line") == -37 and line.text == "-37", "signed hit line")
	await _capture("appearance")
	drawer.get_node("%HitLine/Restore").pressed.emit()
	_check(drawer.tuning.value("line") == 0 and drawer.tuning.value("width") == 125, "reset only the hit line")
	drawer.search.text = "raw input"
	drawer.list.refresh()
	var raw: CheckButton = drawer.get_node("%RawInput")
	_check(raw.is_visible_in_tree() == OS.has_feature("windows"), "Windows Raw Input search")
	if raw.visible:
		raw.button_pressed = false
		_check(Tuning.new().value("raw") == 0, "save raw input")
	drawer.close()
	saved = Tuning.new()
	_check(saved.value("song", "chart") == 18 and saved.value("stars") == Tuning.SUNNY, "preserve offset and star system")
	drawer.queue_free()
	await process_frame
	print("Play preferences: %d errors" % _errors)
	quit(int(_errors != 0))
