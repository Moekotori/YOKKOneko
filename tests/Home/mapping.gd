extends SceneTree
## Isolated settings, no real keyboard or music required.
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		printerr(label)
		_errors += 1

func _key(code: int, down: bool) -> void:
	var key := InputEventKey.new()
	key.keycode = code
	key.physical_keycode = code
	key.pressed = down
	root.push_input(key, true)

func _touch(board: Control, lane: int, down: bool) -> void:
	var tap := InputEventScreenTouch.new()
	tap.position = board.get_global_transform_with_canvas() * (board.size * Vector2((lane + 0.5) / 7, 0.85))
	tap.pressed = down
	tap.index = lane
	root.push_input(tap, true)

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var drawer = load("res://pages/settings/drawer.tscn").instantiate()
	drawer.hide()
	root.add_child(drawer)
	drawer.shortcuts = preload("res://app/shortcuts.gd").new()
	drawer.shortcuts.values["7K"][0] = KEY_Z
	drawer.shortcuts.values.center_alt[0] = KEY_V
	drawer.open(0.55, false, false, true, 0.68, 0.68, 0.55)
	await process_frame
	drawer.search.text = "映射"
	drawer.search.text_changed.emit("映射")
	await process_frame
	var entry := drawer.get_node("%PracticeSeven") as Button
	_check(entry.is_visible_in_tree(), "Search mapping")
	entry.pressed.emit()
	await process_frame
	var panel: Node = drawer.get_node("MappingPractice")
	var board := panel.get_node("%Lanes") as Control
	var model := panel.get_node("Mapping")
	var keys: PackedInt32Array = drawer.shortcuts.lanes(7, true)
	_check(board.captions[0] == "Z" and board.captions[3].contains("V"), "Saved captions")
	panel.get_node("%Hints").button_pressed = false
	_check(not board._hints, "Blind practice")
	panel.get_node("%Hints").button_pressed = true
	for i in 5:
		panel.get_node("%Lessons").get_child(i).pressed.emit()
		_check(model.Total == [21, 11, 18, 21, 35][i], "Lesson size")
		var seen := {}
		for step in model.Total:
			var prompt: int = model.Prompt(0)
			var lanes := 0
			for down in [true, false]:
				for lane in 7:
					if prompt & (1 << lane):
						_key(keys[lane], down)
						if down:
							lanes += 1
			_check(lanes == [1, 2, 2, 2, 3][i] and (i != 1 or (prompt & 65) != 0)
				and (i != 2 or (prompt & 8) != 0), "Lesson shape")
			seen[prompt] = true
		_check(seen.size() == [7, 11, 6, 21, 35][i] and model.FirstTry == model.Total, "Coverage")
	panel.get_node("%Thumb").pressed.emit()
	await process_frame
	if OS.has_environment("NEKO_MAPPING_CAPTURE") and DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(OS.get_environment("NEKO_MAPPING_CAPTURE"))
	var target: int = model.Prompt(0)
	var other := 0
	for i in 7:
		if i != 3 and target & (1 << i):
			other = i
	var extra := 0 if other != 0 else 1
	_key(keys[extra], true)
	_key(keys[extra], false)
	_check(model.Wrong == 1 << extra and not model.Incomplete, "Mark extra lane")
	_key(KEY_V, true)
	_key(KEY_SPACE, true)
	_key(KEY_V, false)
	_check(model.Held == 8, "Alternate center handoff")
	_key(KEY_SPACE, false)
	_check(model.Completed == 0 and model.Wrong == 1 << other and model.Incomplete, "Mark missing lane")
	_touch(board, other, true)
	_touch(board, 3, true)
	_touch(board, 3, false)
	_touch(board, other, false)
	_check(model.Completed == 1 and model.FirstTry == 0, "Touch chord after retry")
	for step in 17:
		var mask: int = model.Prompt(0)
		for down in [true, false]:
			for i in 7:
				if mask & (1 << i):
					_key(keys[i], down)
	_check(model.Completed == 18 and model.FirstTry == 17 and model.Streak == 17 and
		panel.get_node("%Review").visible, "Full set and accuracy")
	panel.get_node("%Review").pressed.emit()
	_check(model.Total == 1 and model.Prompt(0) == target, "Review wrong prompts only")
	_key(KEY_V, true)
	panel.notification(Node.NOTIFICATION_WM_WINDOW_FOCUS_OUT)
	_check(model.Held == 0 and model.Wrong == 0 and model.Completed == 0, "Focus reset")
	_key(KEY_V, true)
	_touch(board, other, true)
	_key(KEY_V, false)
	_touch(board, other, false)
	_check(model.Completed == 1 and model.Missed == 0, "Mixed input clears review")
	_key(KEY_ESCAPE, true)
	await process_frame
	_check(not drawer.editing_keys and entry.is_visible_in_tree(), "Back to settings")
	print("Mapping errors: ", _errors)
	quit(int(_errors > 0))
