extends SceneTree
## In-memory drawer and pause. No library, player profiles or audio required.
const Tuning := preload("res://app/play_tuning.gd")
const Profiles := preload("res://app/hud_profiles.gd")
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(value: bool, description: String) -> void:
	if not value:
		_errors += 1
		push_error(description)

func _key(code: Key, ctrl := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.ctrl_pressed = ctrl
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _mouse(point: Vector2, down: bool) -> void:
	var event := InputEventMouseButton.new()
	event.position = point
	event.button_index = MOUSE_BUTTON_LEFT
	event.pressed = down
	root.push_input(event, true)

func _click(button: Control) -> void:
	var point := button.get_global_transform_with_canvas() * (button.size / 2)
	_mouse(point, true)
	_mouse(point, false)

func _drag(control: Control, start: Vector2, stop: Vector2, touch := false) -> void:
	var transform := control.get_global_transform_with_canvas()
	var from := transform * start
	var to := transform * stop
	if touch:
		var tap := InputEventScreenTouch.new()
		tap.index = 2
		tap.position = from
		tap.pressed = true
		root.push_input(tap, true)
		var drag := InputEventScreenDrag.new()
		drag.index = 2
		drag.position = to
		drag.relative = to - from
		root.push_input(drag, true)
		tap.pressed = false
		tap.position = to
		root.push_input(tap, true)
	else:
		_mouse(from, true)
		var move := InputEventMouseMotion.new()
		move.position = to
		move.relative = to - from
		move.button_mask = MOUSE_BUTTON_MASK_LEFT
		root.push_input(move, true)
		_mouse(to, false)

func _timing_placement(field: Control) -> void:
	var original: Rect2 = field.HudBounds("HitError")
	var zoom := {"PlayArea": {"scale": 70, "center": Vector2(.35, .45)}}
	field.SetHudLayout(zoom, "", "")
	var reduced: Rect2 = field.HudBounds("PlayArea")
	var rail: Rect2 = field.HudBounds("HitError")
	_check(is_equal_approx(rail.get_center().x, reduced.get_center().x)
		and absf(rail.get_center().y - reduced.end.y) < 60, "rail follows reduced play area")
	field.SetHudLayout({"Clock": {"visible": true, "center": original.get_center() / field.size}}, "", "")
	rail = field.HudBounds("HitError")
	_check(not rail.intersects(field.HudBounds("Clock")) and not rail.is_equal_approx(original),
		"avoid a manually positioned clock")
	var dual := {"HitError": {"show_ms": true}}
	field.SetHudLayout(dual, "", "")
	dual.HitError_2 = {"center": original.get_center() / field.size}
	field.SetHudLayout(dual, "", "")
	_check(field.get_node("HitError/Latest").visible and not field.get_node("HitError_2/Latest").visible
		and not field.HudBounds("HitError").intersects(field.HudBounds("HitError_2")),
		"copied rail is independent and reserves its own position")
	field.SetHudLayout({}, "", "")
	field.ConfigureLanes(100, 60)
	rail = field.HudBounds("HitError")
	_check(not rail.intersects(field.HudBounds("PlayArea")) and Rect2(Vector2.ZERO, field.size).encloses(rail),
		"rail clears keys that reach the bottom edge")
	zoom.HitError = {"center": Vector2(.5, .5), "scale": 75}
	field.SetHudLayout(zoom, "", "")
	_check(field.HudBounds("HitError").get_center().is_equal_approx(field.size / 2)
		and is_equal_approx(field.get_node("HitError").scale.x, .75), "manual placement wins")
	field.ConfigureLanes(100, 0)
	field.SetHudLayout({}, "", "")
	_check(field.HudBounds("HitError").is_equal_approx(original), "reset restores exact auto placement")

func _playfield(editor: Control, field: Control, handles: Control) -> void:
	var original: Rect2 = field.HudBounds(Profiles.AREA)
	var score: Rect2 = field.HudBounds("Score")
	var combo: Rect2 = field.HudBounds("Combo")
	var edit := editor.get_node("%Inspector/Edit")
	_click(editor.get_node("%Inspector/PlayArea"))
	_check(edit.get_node("Width").is_visible_in_tree() and not edit.get_node("Opacity").visible,
		"playfield has independent width and height")
	_key(KEY_DELETE)
	_check(field.get_node("PlayArea").visible and editor._draft.current.is_empty(), "cannot hide lanes")
	_key(KEY_MINUS)
	_check(editor._draft.value("scale") == 95, "zoom by keyboard")
	var wheel := InputEventMouseButton.new()
	wheel.position = handles.get_global_transform_with_canvas() * (original.get_center() + Vector2(80, 200))
	wheel.button_index = MOUSE_BUTTON_WHEEL_UP
	wheel.pressed = true
	root.push_input(wheel, true)
	wheel.pressed = false
	root.push_input(wheel, true)
	_check(editor._draft.value("scale") == 100, "wheel zoom under cursor")
	edit.get_node("Scale").value = 70
	var reduced: Rect2 = field.HudBounds(Profiles.AREA)
	_check(reduced.size.is_equal_approx(original.size * .7), "uniform zoom")
	var to := Vector2(665, 598)
	_drag(handles, reduced.get_center() + Vector2(0, 165), to + Vector2(0, 165), true)
	var moved: Rect2 = field.HudBounds(Profiles.AREA)
	_check(moved.get_center().distance_to(to) < 1 and field.HudBounds("Score").is_equal_approx(score),
		"move playfield independently of score")
	_check(field.HudBounds("Combo").get_center().distance_to(to + (combo.get_center() - original.get_center()) * .7) < 1,
		"unplaced combo follows the playfield")
	var right := Vector2(moved.end.x, moved.get_center().y)
	_drag(handles, right, right + Vector2(moved.size.x * .1, 0))
	var bottom: Vector2 = handles._grip(field.HudBounds(Profiles.AREA), 1)
	_check(not field.HudBounds("HitError").grow(16).has_point(bottom), "height grip clears timing rail")
	_drag(handles, bottom, bottom - Vector2(0, moved.size.y * .1), true)
	var resized: Rect2 = field.HudBounds(Profiles.AREA)
	_check(resized.size.is_equal_approx(reduced.size * Vector2(1.2, .8)), "stretch one axis with each grip")
	_key(KEY_Z, true)
	_check(field.HudBounds(Profiles.AREA).size.is_equal_approx(reduced.size * Vector2(1.2, 1)), "undo one grip")
	_key(KEY_Y, true)
	editor._replace(-3)
	_check(field.HudBounds(Profiles.AREA).is_equal_approx(resized) and field.get_node("Keys").visible,
		"information preset leaves the playfield in place")
	_check(field.HudBounds("Keys").end.x < resized.position.x, "untouched key strip fits beside the lanes")
	_key(KEY_Z, true)
	edit.get_node("Height").value = 180
	edit.get_node("Scale").value = 180
	var enlarged: Rect2 = field.HudBounds(Profiles.AREA)
	_check(is_equal_approx(enlarged.size.y, field.size.y) and field.get_node("PlayArea/Lanes").position.y < 0,
		"oversize zoom clips at approach edge")
	_check(field.HudBounds("Rating").get_center().y - field.HudBounds("Combo").get_center().y >= 80,
		"magnification keeps feedback separated and visible")
	_click(edit.get_node("Reset"))
	_check(field.HudBounds(Profiles.AREA).is_equal_approx(original) and field.HudBounds("Combo").is_equal_approx(combo),
		"restore playfield and automatic combo anchor")

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560,1440)
	var tuning := Tuning.new(false)
	var drawer: Control = load("res://pages/settings/drawer.tscn").instantiate()
	drawer.preview = true
	drawer.tuning = tuning
	root.add_child(drawer)
	drawer.open(0.5, false, false, true, 0.68, 0.68, 0.55)
	drawer.search.text = "hud"
	drawer.list.refresh()
	await process_frame
	_check(drawer.get_node("%EditHud").is_visible_in_tree(), "locate layout by search")
	_click(drawer.get_node("%EditHud"))
	await process_frame
	var editor: Control = drawer.get_node("HudEditor")
	var field := editor.get_node("%Field")
	var handles: Control = editor.get_node("%Handles")
	_timing_placement(field)
	_playfield(editor, field, handles)
	var combo: Rect2 = field.HudBounds("Combo")
	var rail: Rect2 = field.HudBounds("HitError")
	var reading: Label = field.get_node("HitError/Latest")
	_check(field.get_node("HitError").find_children("*", "Label", true, false) == [reading],
		"only the optional ms reading has text")
	_check(field.HudDefaultVisible("HitError") and not reading.visible and reading.text.is_empty()
		and is_equal_approx(rail.get_center().x, field.size.x / 2) and rail.end.y <= field.size.y, "timing sample")
	_drag(handles, rail.get_center(), Vector2(460, 750))
	_check(field.HudBounds("HitError").get_center().distance_to(Vector2(460, 750)) < 1, "move hit error bar")
	_key(KEY_Z, true)
	_check(field.HudBounds("HitError").is_equal_approx(rail), "restore default timing anchor")
	_click(editor.get_node("%Inspector/List/Items/HitError/Eye"))
	_check(not field.get_node("HitError").visible, "hide hit error bar")
	_key(KEY_Z, true)
	_check(field.get_node("HitError").visible, "restore hit error bar")
	var show_ms: CheckButton = editor.get_node("%Inspector/Edit/ShowMs")
	_check(show_ms.is_visible_in_tree() and not show_ms.button_pressed, "millisecond reading defaults off")
	_click(show_ms)
	_check(reading.visible and reading.text == "-12.5 ms" and field.HudBounds("HitError").is_equal_approx(rail),
		"enable millisecond reading without moving rail")
	_key(KEY_Z, true)
	_check(not reading.visible and not show_ms.button_pressed, "undo millisecond reading")
	_key(KEY_Y, true)
	_check(reading.visible and show_ms.button_pressed, "redo millisecond reading")
	_check(not editor.get_node("%Field").is_processing() and field.get_node("Combo").visible, "static sample")
	# Test free dragging independently of nearby judgement edges. The
	# following touch and edge cases exercise snapping with it restored.
	handles.snapping = false
	_drag(handles, combo.get_center(), Vector2(320, 390))
	handles.snapping = true
	var moved: Rect2 = field.HudBounds("Combo")
	_check(moved.get_center().distance_to(Vector2(320,390)) < 1, "drag lands at cursor")
	_key(KEY_Z, true)
	_check(field.HudBounds("Combo").is_equal_approx(combo), "one undo per gesture")
	_key(KEY_Y, true)
	_check(field.HudBounds("Combo").is_equal_approx(moved), "redo drag")
	_drag(handles, moved.end, moved.end + moved.size * 0.25)
	_check(is_equal_approx(field.get_node("Combo").scale.x, 1.5), "resize grip")
	_drag(handles, moved.get_center(), Vector2(957, 550), true)
	_check(is_equal_approx(field.HudBounds("Combo").get_center().x, 960.0), "touch drag snaps to center")
	_key(KEY_LEFT)
	_check(is_equal_approx(field.HudBounds("Combo").get_center().x, 959.0), "nudge bypasses snap")
	var edit := editor.get_node("%Inspector/Edit")
	var palette := edit.get_node("Colors")
	# The swatches are first laid out when a colorable item is selected.
	await process_frame
	_click(palette._swatches[0])
	var label: Label = field.get_node("Combo")
	_check(label.get_theme_color("font_color").is_equal_approx(Color("ff87b1")), "swatch changes live label")
	_click(palette.get_node("Auto"))
	_check(label.get_theme_color("font_color").is_equal_approx(Color.WHITE), "restore color only")
	_key(KEY_Z, true)
	_check(label.get_theme_color("font_color").is_equal_approx(Color("ff87b1")), "undo color reset")
	var opacity := edit.get_node("Opacity") as HSlider
	_drag(opacity, opacity.size * Vector2(.96, .5), opacity.size * .5)
	_check(absf(label.modulate.a - .55) < .02, "opacity slider")
	_key(KEY_Z, true)
	_check(is_equal_approx(label.modulate.a, 1.0), "one undo per slider stroke")
	edit.get_node("X").value = 480
	_check(is_equal_approx(field.HudBounds("Combo").get_center().x, 480.0), "numeric center control")
	var right: float = field.HudBounds("Score").end.x
	var near := Vector2(right - field.HudBounds("Combo").size.x / 2 - 6, 550)
	_drag(handles, field.HudBounds("Combo").get_center(), near)
	_check(is_equal_approx(field.HudBounds("Combo").end.x, right), "snap right edges of unequal boxes")
	_key(KEY_Z, true)
	_click(editor.get_node("%Inspector/List/Items/Score/Eye"))
	_check(not field.get_node("Score").visible, "hide score")
	_click(editor.get_node("%Inspector/Tabs/Info"))
	await process_frame
	_click(editor.get_node("%Inspector/List/Items/Track/Eye"))
	_check(field.get_node("Track").visible, "show optional title")
	_click(editor.get_node("%Seven"))
	_check(not reading.visible, "7K does not inherit 4K millisecond reading")
	_check(field.get_node("Score").visible and not field.get_node("Track").visible, "7K draft isolated")
	editor.get_node("%Preset").item_selected.emit(4)
	_check(not field.get_node("Score").visible and field.get_node("Track").visible, "copy from 4K")
	_key(KEY_Z, true)
	_check(field.get_node("Score").visible, "undo copy")
	_key(KEY_Z, true)
	_check(editor.get_node("%Four").button_pressed and not editor.get_node("%Seven").button_pressed, "undo reselects exactly one mode")
	_key(KEY_Y, true)
	_check(field.get_node("Track").visible, "redo edits original mode")
	_click(editor.get_node("%Preview"))
	_check(not handles.visible and field.get_global_rect().size.is_equal_approx(editor.size), "full preview")
	_key(KEY_ESCAPE)
	_check(handles.visible and editor.visible, "escape from preview")
	_click(editor.get_node("%Preview"))
	_click(editor.get_node("%ExitPreview"))
	_check(handles.visible and editor.visible, "tap the preview to edit")
	_click(editor.get_node("%Apply"))
	await process_frame
	_check(not drawer.editing_keys and tuning.hud.layout(4).has("Combo") and tuning.hud.layout(7).is_empty(), "apply and return")
	var stored := tuning.hud.layout(4)
	_check(stored.get("HitError", {}).get("show_ms", false), "saved millisecond preference")
	_check(drawer.get_node("%HudRow/Restore").visible, "settings marks modified HUD")
	_click(drawer.get_node("%EditHud"))
	await process_frame
	editor = drawer.get_node("HudEditor")
	_check(editor.get_node("%Field/HitError/Latest").visible, "restore enabled millisecond preview")
	_click(editor.get_node("%Reset"))
	_check(not editor.get_node("%Field/HitError/Latest").visible, "default layout hides milliseconds")
	_check(editor._draft.current.is_empty(), "reset")
	_key(KEY_ESCAPE)
	_check(tuning.hud.layout(4) == stored and not drawer.editing_keys, "cancel reset")
	await process_frame
	tuning.hud.save({7: {"Clock": {"visible": true}}})
	_click(drawer.get_node("%HudRow/Restore"))
	await process_frame
	editor = drawer.get_node("HudEditor")
	_check(editor._draft.layouts[4].is_empty() and editor._draft.layouts[7].is_empty(), "reset all groups in draft")
	_key(KEY_Z, true)
	_check(editor._draft.layouts[4] == stored and editor._draft.layouts[7].has("Clock"), "undo all in one step")
	_key(KEY_Y, true)
	_key(KEY_ESCAPE)
	_check(tuning.hud.layout(4) == stored and tuning.hud.layout(7).has("Clock"), "cancel global reset")
	drawer.queue_free()
	await process_frame
	var preview: Node = load("res://dev/pause_preview.tscn").instantiate()
	root.add_child(preview)
	var pause := preview.get_node("PauseMenu")
	pause.tuning = tuning
	pause.get_node("Entrance").finish()
	await process_frame
	_check(not pause.get_node("%EditHud").is_visible_in_tree(), "layout editing is inside pause settings")
	_click(pause.get_node("%Tune"))
	await process_frame
	await process_frame
	_check(pause.get_node("%EditHud").is_visible_in_tree(), "settings expose the layout editor")
	_click(pause.get_node("%EditHud"))
	await process_frame
	editor = pause.get_node("HudEditor")
	_check(pause.editing_hud and not editor.get_node("%Field/Score").visible, "pause uses the same profile")
	_key(KEY_ESCAPE)
	_check(not pause.editing_hud and pause.get_node("%EditHud").is_visible_in_tree()
		and pause.get_node("%Tune").button_pressed, "cancel returns to pause settings")
	_click(pause.get_node("%Tune"))
	_check(pause.get_node("%Jacket").is_visible_in_tree(), "the same gear closes settings")
	preview.queue_free()
	await process_frame
	var profiles := Profiles.new()
	profiles.save({0: {"Score": {"scale": -10, "center": Vector2(NAN, 0), "visible": "bad", "opacity": 400},
		"PlayArea": {"width": -1, "height": 500, "center": Vector2(5, -4), "visible": false, "opacity": 10},
		"Bogus": {"visible": true}}})
	var clean: Dictionary = profiles.layout(16)
	_check(not clean.has("Bogus") and clean.Score.scale == Profiles.MIN_SCALE and not clean.Score.has("center")
		and not clean.Score.has("visible"), "filter invalid configuration and group other lanes")
	_check(clean.PlayArea == {"width": Profiles.MIN_SCALE, "height": Profiles.AREA_MAX, "center": Vector2.RIGHT},
		"invalid playfield settings cannot hide or invert the stage")
	print("HUD layout: %d errors" % _errors)
	quit(int(_errors != 0))
