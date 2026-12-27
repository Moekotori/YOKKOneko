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

func _fold_preview(page: Node, keys: BaseButton) -> void:
	var heading := keys.get_node("Heading") as BaseButton
	var field := keys.get_node("Lanes") as Control
	var strip := keys.get_node("Density") as Control
	var compact := keys.get_global_rect()
	var title: Vector2 = heading.get_node("Title").get_global_rect().get_center()
	var arrow := Vector2(compact.end.x - 23, compact.position.y + heading.size.y / 2)
	var profile := {"duration": 180.0, "press": PackedFloat32Array([2, 5]),
		"release": PackedFloat32Array([0, 1]), "bpm": PackedFloat32Array([120, 150])}
	keys.set_timeline(profile, 180.0, false)
	var height := field.size.y
	_click(title)
	keys._slide.custom_step(0.08)
	var midway := keys.size.y
	_check(midway > heading.size.y and midway < compact.size.y and is_equal_approx(field.size.y, height),
		"Folding clips the preview without scaling the lanes")
	_click(arrow)
	_check(is_equal_approx(keys.size.y, midway), "Reversing a fold starts at the current height")
	keys._slide.custom_step(0.3)
	_check(keys.get_global_rect() == compact and strip.visible, "Restore the full preview on reversal")
	_click(arrow)
	keys._slide.custom_step(0.3)
	_check(keys.size.y == heading.size.y and not field.visible and not strip.visible
		and not keys.get_node("Listen").visible, "Fold to just the preview heading")
	_click(compact.get_center())
	_click(heading.get_node("Overview").get_global_rect().get_center())
	_check(not keys.button_pressed and heading.button_pressed, "Empty space and Overview never toggle the preview")
	keys.tick(135.0)
	_click(heading.get_node("Zoom").get_global_rect().get_center())
	_check(keys.button_pressed and field.visible and field._now == 135000 and strip.visible
		and heading.get_node("Readout").text.contains("150 BPM"), "Zoom from folded at the current playhead")
	_click(keys.get_global_rect().get_center())
	_check(not keys.button_pressed and not field.visible, "Leaving zoom restores the folded state")
	page._difficulty(1)
	_check(not keys.visible, "Scores still replace a folded preview")
	page._select(0, 0)
	_check(keys.visible and not field.visible, "Keep the fold across songs")
	page._select(2, 0)
	keys.set_timeline(profile, 180.0, true)
	keys.tick(9.0)
	_check(not strip.visible and not field.visible, "New chart data cannot reopen the preview")
	_click(title)
	keys._slide.custom_step(0.3)
	_check(keys.get_global_rect() == compact and strip.visible and field.visible and field._now == 9000,
		"Unfold at the paused position after a difficulty change")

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
	var replay := details.get_node("Scores/Replays") as BaseButton
	details.show_replay_count(1)
	keys.set_timeline({"duration": 93.0, "press": PackedFloat32Array([16.3]),
		"release": PackedFloat32Array([0]), "bpm": PackedFloat32Array([195])}, 93.0, false)
	var readout := keys.get_node("Heading/Readout") as Label
	_check(replay.visible and readout.visible and not replay.get_global_rect().intersects(compact),
		"Keep replays clear of the preview readout and controls")
	_click(compact.get_center())
	var large := keys.get_global_rect()
	_check(keys.button_pressed and not info.visible and large.size.y > compact.size.y and
		large.size.x > compact.size.x and large.end.y == compact.end.y, "Expand without covering transport")
	_check(not replay.get_global_rect().intersects(large) and details.get_global_rect().encloses(replay.get_global_rect()),
		"Replays stay beside the enlarged preview within the details area")
	_click(Vector2(large.end.x - 20, large.position.y + 23))
	_check(not keys.button_pressed and info.visible, "Click the expanded header to restore details")
	_check(not replay.get_global_rect().intersects(compact) and replay.position.y == keys.position.y,
		"Restore the replay entry alongside the compact preview")
	details.show_replay_count(0)
	_click(compact.get_center())
	_check(keys.button_pressed, "Reopen the preview before Escape")
	var escape := InputEventKey.new()
	escape.keycode = KEY_ESCAPE
	escape.pressed = true
	root.push_input(escape, true)
	escape.pressed = false
	root.push_input(escape, true)
	_check(not keys.button_pressed and info.visible and field._now == 1250, "Escape keeps the selected position")
	_fold_preview(page, keys)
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
