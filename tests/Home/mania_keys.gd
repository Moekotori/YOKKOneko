extends SceneTree
## Exercise the physical layout, editor and config path without touching the user's profile.
const Profile := preload("res://app/shortcuts.gd")
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		printerr(label)
		errors += 1

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var profile := Profile.new()
	var file := "user://mania-bindings-%d.cfg" % OS.get_process_id()
	var legacy := ConfigFile.new()
	legacy.set_value("bindings", "retry", [KEY_T])
	legacy.save(file)
	profile.restore(file)
	_check(profile.values.retry == [KEY_T], "Custom retry preserved")
	for width: int in range(1, 21):
		var row := profile.lanes(width, true)
		_check(row.size() == width and KEY_T not in row and not Profile.conflict(profile.values),
			"Unique mania bindings at %dK" % width)
	for width: int in Profile.BMS_WIDTHS:
		_check(profile.lanes(width) != profile.lanes(width, true), "Independent layout at %dK" % width)
	var editor = load("res://pages/settings/shortcuts.tscn").instantiate()
	editor.profile = profile
	root.add_child(editor)
	editor.get_node("%Mania").select("20K")
	await process_frame
	await process_frame
	var cap: Button = editor._buttons["20K"][19]
	_check(cap.is_visible_in_tree() and editor.get_node("Card").get_global_rect().encloses(cap.get_global_rect()), "Last key visible")
	cap.pressed.emit()
	var event := InputEventKey.new()
	event.keycode = KEY_Z
	event.physical_keycode = KEY_Z
	event.pressed = true
	root.push_input(event, true)
	_check(editor._draft["20K"][19] == KEY_Z and profile.apply(editor._draft, "", file), "20K reassignment")
	var saved := Profile.new()
	saved.restore(file)
	_check(saved.lanes(20, true)[19] == KEY_Z and saved.lanes(16) == profile.lanes(16), "Independent after restart")
	editor.get_node("%External").button_pressed = true
	var devices = editor.get_node("%DeviceKeys")
	devices.get_node("%Mania").select("20K")
	await process_frame
	await process_frame
	_check(devices._caps["20K"][19].is_visible_in_tree(), "Last device binding visible")
	DirAccess.remove_absolute(file)
	editor.queue_free()
	await process_frame
	print("Mania binding checks: %d errors" % errors)
	quit(1 if errors else 0)
