extends SceneTree
## Run with temporary APPDATA and NEKO_ISOLATED_ROUND=1 on Windows.
## Pass --skin for a profile whose active skin has score digits.
const Profiles := preload("res://app/hud_profiles.gd")
const BRICK := "9626c431-655a-48cc-a86d-45391f3d87c4"
var _page: Control
var _limit: int
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _state(target: String) -> bool:
	while _page._state != target and _page._state != "error" and Time.get_ticks_msec() < _limit:
		await process_frame
	if _page._state == target:
		return true
	push_error("HUD expected %s, got %s %s" % [target, _page._state, _page.get_node("Overlay/Card/Details").text])
	quit(1)
	return false

func _touch(field: Control, at: Vector2, down: bool) -> void:
	var press := InputEventScreenTouch.new()
	press.index = 1
	press.position = field.get_global_transform_with_canvas() * at
	press.pressed = down
	root.push_input(press, true)

func _key(code: Key, shift := false) -> void:
	var key := InputEventKey.new()
	key.keycode = code
	key.physical_keycode = code
	key.shift_pressed = shift
	key.pressed = true
	root.push_input(key, true)
	key.pressed = false
	root.push_input(key, true)

func _switch_to_builtin(pause: Control, field: Control, keys: int) -> void:
	_check(_page.tuning.hud.save({keys: {"PlayArea": {"scale": 86}}}, BRICK) == OK, "seed another layout")
	var picker: Control = pause.skin_picker
	pause.get_node("%Options").pressed.emit()
	while picker._busy and Time.get_ticks_msec() < _limit:
		await process_frame
	if not picker.visible or not picker.list.item_count:
		_check(false, "no skins in pause")
		return
	_check(picker.list.get_item_metadata(0).id == BRICK, "first default must be Frost Brick")
	picker.list.select(0)
	picker.list.item_selected.emit(0)
	while picker._busy and Time.get_ticks_msec() < _limit:
		await process_frame
	picker.get_node("%Apply").pressed.emit()
	while picker._busy and Time.get_ticks_msec() < _limit:
		await process_frame
	_check(not picker.visible and field.HudSkinId() == BRICK, "switched to built-in while paused")
	_page._continue()
	if not await _state("playing"):
		return
	await process_frame
	_check(field.get_node("PlayArea/Lanes").scale.is_equal_approx(Vector2(.86, .86))
		and not field.get_node("Keys").visible and not field.HudUsesArtwork("Score"),
		"resume automatically switches playfield and widgets")

func _run() -> void:
	if OS.get_environment("NEKO_ISOLATED_ROUND") != "1":
		printerr("Use temporary APPDATA and NEKO_ISOLATED_ROUND=1")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var app: Node = load("res://app/windows.tscn").instantiate()
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	_limit = Time.get_ticks_msec() + 5500
	await app._enter_play("@builtin")
	_page = app.get_node("Play")
	var select := _page.get_node("Select")
	while (select._chart.is_empty() or select._busy()) and Time.get_ticks_msec() < _limit:
		await process_frame
	var target := 7 if "--7k" in OS.get_cmdline_user_args() else 4
	if select._chart.get("keys") != target:
		select.navigation.set_keys(target)
		while (select._chart.get("keys") != target or select._busy()) and Time.get_ticks_msec() < _limit:
			await process_frame
	if select._chart.get("keys") != target:
		push_error("No built-in %dK chart" % target)
		quit(1)
		return
	var chart: Dictionary = select._chart.duplicate()
	var keys: int = chart.keys
	var data := {"Score": {"center": Vector2(0.16, 0.25), "scale": 75, "opacity": 85, "color": Color(.75, 1, .5)},
		"Clock": {"visible": true}, "Track": {"visible": true}, "Grades": {"visible": true},
		"Progress": {"scale": 50, "center": Vector2(0.5, 0.98)}, "Combo": {"visible": false}}
	data.Score_2 = {"center": Vector2(.16, .35), "builtin": true, "style": "stripe"}
	data.Clock_2 = {"center": Vector2(.16, .45), "style": "glass"}
	data.Keys_2 = {"center": Vector2(.16, .55), "scale": 70}
	data.Flow_2 = {"center": Vector2(.16, .64), "style": "glass"}
	data.Text = {"visible": true, "template": "{Title} · {Keys}K"}
	data.Text_2 = {"center": Vector2(.16, .76), "template": "{Combo}× {UR} UR {CPS} CPS"}
	data.PP = {"visible": true}
	data.UR = {"visible": true}
	data.CPS_2 = {"style": "neon"}
	var sticker := Image.create(30, 60, false, Image.FORMAT_RGBA8)
	sticker.fill(Color("80eade76"))
	sticker.save_png("user://hud-test.png")
	var asset: String = _page.tuning.hud.pictures.import_file("user://hud-test.png")
	data.Image = {"visible": true, "image": asset, "scale": 45}
	data.Image_2 = {"image": asset, "style": "stripe", "scale": 20}
	data.Image_3 = {"image": "f".repeat(64)}
	data.PlayArea = {"center": Vector2(.62, .56), "scale": 76, "width": 114, "height": 92}
	if keys == 7:
		data.HitError = {"show_ms": true}
	for id in ["Bpm", "Rate", "MaxCombo", "Misses", "Remaining", "Percent", "Keys"]:
		data[id] = {"visible": true}
	var expected_skin := BRICK
	if "--skin" in OS.get_cmdline_user_args():
		var choices: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("user://skins/selection.json"))
		expected_skin = choices.Seven if keys == 7 else choices.Four
	_check(_page.tuning.hud.save({keys: data}, expected_skin) == OK, "save isolated profile")
	_page.tuning.hud.release_pictures()
	DirAccess.remove_absolute("user://hud-test.png")
	var restored := Profiles.new(true)
	_check(restored.layout(keys, expected_skin) == data, "persisted values")
	chart.merge({"from": 0, "to": 2600, "loop": false})
	_page._begin(chart.index, chart)
	if not await _state("playing"):
		return
	await process_frame
	var field: Control = _page.get_node("Field")
	_check(field.HudSkinId() == expected_skin, "profile follows prepared skin")
	_check(field.get_node("Image").visible and field.get_node("Image").texture != null
		and field.get_node("Image").texture == field.get_node("Image_2").texture
		and not field.get_node("Image_3").visible, "load persistent image once and omit missing content")
	_check(field.get_node("HitError").visible and not field.get_node("HitError/Latest").visible,
		"timing rail starts empty without a fabricated hit")
	var stage: Rect2 = field.HudBounds("PlayArea")
	var lanes: Control = field.get_node("PlayArea/Lanes")
	_check(stage.get_center().distance_to(field.size * data.PlayArea.center) < 1 and
		lanes.scale.is_equal_approx(Vector2(.8664, .6992)), "restored playfield geometry")
	_check(field.get_node("Keys").visible and field.get_node("MaxCombo").text == "MAX COMBO  0"
		and field.get_node("Misses").text == "MISS  0" and field.get_node("Percent").text != "53.8%"
		and field.get_node("Remaining").text != "−1:12" and field.get_node("Rate").text.begins_with("×")
		and field.get_node("Bpm").text.begins_with("BPM  "), "live statistics replace sample values")
	_check(field.get_node("Score_2").visible and field.get_node("Score_2").text == "0000000" and
		field.get_node("Clock_2").text == field.get_node("Clock").text, "reused score and clock values")
	_check(field.get_node("Text").text == "%s · %dK" % [chart.title, keys] and field.get_node("Text_2").text == "0× 0.0 UR 0 CPS"
		and field.get_node("UR").text == "0.0 UR" and field.get_node("PP").text.ends_with(" pp"), "live metadata and counters")
	_check(not field.get_node("CPS").visible and field.get_node("CPS_2").visible and field.get_node("Flow_2").visible,
		"live copies without a visible original")
	var outside := Vector2(stage.get_center().x, stage.position.y - 18)
	_touch(field, outside, true)
	_check(not field.LanePressed(floori(keys / 2.0)), "no press above the cropped lanes")
	_touch(field, outside, false)
	for lane: int in [0, keys - 1]:
		var target_point := stage.position + stage.size * Vector2((lane + .5) / keys, .78)
		_touch(field, target_point, true)
		_check(field.LanePressed(lane), "transformed lane %d" % lane)
		_touch(field, outside, false)
		_check(not field.LanePressed(lane), "release outside the resized playfield")
	await process_frame
	await process_frame
	_check(field.get_node("CPS_2").text == "2 CPS" and field.get_node("Text_2").text.ends_with("2 CPS"),
		"two complete touches between draws reach CPS and text")
	var bounds: Rect2 = field.HudBounds("Score")
	var skinned: bool = field.HudUsesArtwork("Score")
	if "--skin" in OS.get_cmdline_user_args():
		_check(skinned, "live sprite score")
	_check(bounds.get_center().distance_to(field.size * Vector2(.16,.25)) < 1.0, "score position")
	_check(is_equal_approx(field.get_node("Score").modulate.a, .85) and
		is_equal_approx(field.get_node("Score").scale.x, .75), "score appearance")
	_check(field.get_node("Score").get_theme_color("font_color").is_equal_approx(data.Score.color), "score color")
	_check(not field.get_node("Combo").visible and field.get_node("Grades").visible and
		field.get_node("Track").text.contains(chart.title) and field.get_node("Clock").text.contains("/"), "readouts")
	_key(KEY_TAB, true)
	await process_frame
	_check(field.get_node("PlayArea").visible, "hiding widgets keeps lanes visible")
	for id: String in Profiles.ITEMS.keys() + ["Score_2", "Clock_2", "CPS_2", "Text_2", "Keys_2", "Flow_2", "Image_2"]:
		_check(not field.get_node(id).visible, "Shift+Tab hides " + id)
	_key(KEY_TAB, true)
	await process_frame
	_check(field.get_node("Score").visible != skinned and not field.get_node("Combo").visible, "global HUD restores preferences")
	_check(field.get_node("HitError").visible, "global HUD restores hit error bar")
	var pause_at: Vector2 = bounds.get_center() if keys == 4 else field.HudBounds("Score_2").get_center()
	_touch(field, pause_at, true)
	_touch(field, pause_at, false)
	if not await _state("paused"):
		return
	var pause := _page.get_node("PauseMenu")
	pause.get_node("%Options").pressed.emit()
	var picker: Control = pause.skin_picker
	while picker._busy and Time.get_ticks_msec() < _limit:
		await process_frame
	picker.get_node("%EditHud").pressed.emit()
	await process_frame
	_check(pause.editing_hud and picker.has_node("HudEditor"), "pause skin picker opens the HUD editor")
	_key(KEY_ESCAPE)
	await process_frame
	_check(not pause.editing_hud and picker.get_node("Panel").is_visible_in_tree(), "cancel returns to pause skins")
	picker.close()
	pause.get_node("%Tune").grab_focus()
	_key(KEY_ENTER)
	_check(pause.get_node("%EditHud").is_visible_in_tree(), "keyboard opens pause settings")
	pause.get_node("%EditHud").grab_focus()
	_key(KEY_ENTER)
	await process_frame
	var editor := pause.get_node("HudEditor")
	_check(editor._draft.mode == keys, "current key mode")
	var chooser := editor.get_node("%SkinChooser")
	while chooser.get_node("Select").disabled and Time.get_ticks_msec() < _limit:
		await process_frame
	var sample := editor.get_node("%Field")
	_check(sample.get_node("HitError/Latest").visible == (keys == 7), "per-mode millisecond preference in pause")
	_check(not chooser.get_node("Select").disabled and not chooser._failed, "pause skin loaded")
	_check(editor._draft.skin == expected_skin, "pause editor targets the live profile")
	_check(sample.HudUsesArtwork("Score") == skinned and sample.HudBounds("Score").is_equal_approx(bounds),
		"pause preview matches the live field")
	_check(sample.HudBounds("PlayArea").is_equal_approx(stage), "paused editor uses the live playfield")
	_check(sample.HudBounds("HitError").is_equal_approx(field.HudBounds("HitError")),
		"paused editor and live field share the same timing rail")
	var toggle: CheckButton = editor.get_node("%DanToggle")
	toggle.pressed.emit()
	_check(toggle.button_pressed and sample.get_node("DanMeter").visible and
		editor.get_node("%Inspector/Tabs/Training").button_pressed, "pause enables and selects the live dan meter")
	editor._pick("PlayArea")
	editor._draft.begin()
	editor._adjust("width", 90)
	editor._move(field.size * .5)
	editor._finish()
	editor._pick("Score")
	editor._draft.begin()
	editor._move(field.size * 0.5)
	editor._finish()
	_page._device_command("retry")
	_check(_page._state == "paused" and pause.editing_hud, "controller cannot restart under editor")
	_key(KEY_ENTER)
	await process_frame
	_check(_page._state == "paused" and not pause.editing_hud and pause.get_node("%EditHud").has_focus(true),
		"apply returns keyboard focus to layout editing in pause settings")
	_check(Profiles.new(true).layout(keys, expected_skin).Score.center.is_equal_approx(Vector2(.5,.5)), "save from pause")
	_key(KEY_ESCAPE)
	_check(_page._state == "paused" and pause.get_node("%Jacket").is_visible_in_tree(), "Esc closes settings first")
	_key(KEY_ESCAPE)
	if not await _state("playing"):
		return
	await process_frame
	_check(field.HudBounds("Score").get_center().distance_to(field.size * .5) < 1.0, "reflow on resume")
	_check(field.HudUsesArtwork("Score") == skinned, "keep score style after editing")
	_check(field.get_node("DanMeter").visible and _page.get_node("Round").ShowDanMeter and
		field.get_node("DanMeter/Graph/Density").texture != null, "resume prepares live dan data")
	_check(field.get_node("Image_2").visible and field.get_node("Image_2").texture != null,
		"resume retains copied artwork")
	_check(field.HudBounds("PlayArea").get_center().distance_to(field.size * .5) < 1 and
		is_equal_approx(lanes.scale.x, .684), "apply playfield geometry on resume")
	var point := field.size * .5 + Vector2(24, 0)
	_touch(field, point, true)
	_check(_page._state == "playing" and field.LanePressed(floori(keys / 2.0)), "lane input wins over score")
	_touch(field, point, false)
	var corner := Vector2(field.size.x - 50, 50)
	_touch(field, corner, true)
	_touch(field, corner, false)
	if not await _state("paused"):
		return
	if expected_skin != BRICK:
		await _switch_to_builtin(pause, field, keys)
	_page.get_node("Round").Leave()
	if not await _state("select"):
		return
	_check(_page.tuning.hud.save({keys: {}}, expected_skin) == OK and Profiles.new(true).layout(keys, expected_skin).is_empty(), "persist reset")
	print("HUD round ", keys, "K: ", _errors, " errors")
	quit(int(_errors != 0))
