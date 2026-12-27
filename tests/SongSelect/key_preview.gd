extends SceneTree
## Drive the selection controls with a paused playhead and synthetic lane times.

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, reason: String) -> void:
	if not ok:
		_errors += 1
		push_error(reason)

func _click(point: Vector2) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		root.push_input(event, true)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	await process_frame
	var page := fixture.get_node("Select")
	var details := page.get_node("Surface/Details")
	var info := details.get_node("Info")
	var keys := details.get_node("Scores/Keys") as BaseButton
	var field := keys.get_node("Lanes") as Control
	page._select(2, 0)
	_check(keys.visible and keys.disabled and not field.visible and keys.get_node("Heading/Unplayed").visible
			and not keys.get_node("Heading/Title").visible, "Show only the empty message without a preview clock")
	details.enable_preview(true)
	details.tick(1.25)
	details.load_pattern([PackedInt32Array([1100, 1450]), PackedInt32Array([1310, 1310]),
		PackedInt32Array(), PackedInt32Array([1500, 1500])])
	await process_frame
	var compact := keys.get_global_rect()
	_check(field._now == 1250 and field._lanes.size() == 4, "Keep a seek completed before the notes arrived")
	_check(not keys.get_node("Heading/Unplayed").visible, "Hide the empty score message while previewing")
	_check(compact.size.x >= 540 and compact.size.y >= 500, "Fill the available score area")
	_check(field.visible and compact.end.y - field.get_global_rect().end.y < 24, "No keyboard row beneath the notes")
	_click(compact.get_center())
	var large := keys.get_global_rect()
	_check(keys.button_pressed and not info.visible and large.size.y > compact.size.y and
		large.size.x > compact.size.x and large.end.y == compact.end.y, "Expand without covering transport")
	_click(Vector2(large.end.x - 20, large.position.y + 23))
	_check(not keys.button_pressed and info.visible, "Click the expanded header to restore details")
	_click(compact.get_center())
	_check(keys.button_pressed, "Reopen the preview before Escape")
	var escape := InputEventKey.new()
	escape.keycode = KEY_ESCAPE
	escape.pressed = true
	root.push_input(escape, true)
	escape.pressed = false
	root.push_input(escape, true)
	_check(not keys.button_pressed and info.visible and field._now == 1250, "Escape keeps the selected position")
	_click(compact.get_center())
	page._difficulty(2)
	_check(info.visible and not keys.button_pressed and field._lanes.is_empty(),
		"Switching difficulty clears the expanded chart and old notes")
	var seven := []
	for i in 7:
		seven.append(PackedInt32Array([1200 + i * 20, 1200 + i * 20]))
	details.load_pattern(seven)
	_click(keys.get_global_rect().get_center())
	_check(keys.button_pressed and field._lanes.size() == 7 and field.size.y > compact.size.y,
		"Expand the seven-lane layout")
	details.enable_motion(false)
	_check(keys.disabled and not keys.button_pressed and info.visible and not field.visible
		and keys.get_node("Heading/Unplayed").visible,
		"Reduced motion hides the notes and restores the empty message")
	page._difficulty(1)
	_check(not keys.visible and info.visible, "Played difficulty retains the score list")
	print("Key preview: %d errors" % _errors)
	quit(int(_errors != 0))
