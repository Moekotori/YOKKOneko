extends SceneTree
## Drive the picker with real GUI events, without audio or user preferences.

var errors := 0
var rates: Array[float] = []
var ods: Array[float] = []

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		push_error(label)
		errors += 1

func _mouse(at: Vector2, pressed: bool) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.position = at
	event.pressed = pressed
	root.push_input(event, true)

func _click(node: Control) -> void:
	var at := node.get_global_rect().get_center()
	_mouse(at, true)
	_mouse(at, false)

func _key(code: Key, shift := false, ctrl := false, echo := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.shift_pressed = shift
	event.ctrl_pressed = ctrl
	event.echo = echo
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _move_slider(slider: HSlider, end: float) -> Vector2:
	var rect := slider.get_global_rect()
	var at := rect.get_center()
	_mouse(at, true)
	for ratio in [0.3, 0.6, end]:
		var event := InputEventMouseMotion.new()
		event.position = Vector2(rect.position.x + rect.size.x * ratio, at.y)
		event.relative = event.position - at
		event.button_mask = MOUSE_BUTTON_MASK_LEFT
		root.push_input(event, true)
		at = event.position
	return at

func _drag(slider: HSlider, end: float, commits: Array[float]) -> void:
	var at := _move_slider(slider, end)
	_check(commits.is_empty(), "Drag should not save or restart preview before release")
	_mouse(at, false)
	_check(commits.size() == 1, "Each drag should commit once")

func _run() -> void:
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	var page := fixture.get_node("Select")
	page.configure({"gain": 0.0, "muted": true, "motion": false})
	var mods := fixture.get_node("Mods")
	var judge := fixture.get_node("Judgement")
	var panel := page.get_node("Popovers/Scroll")
	var rate := panel.get_node("Playback")
	var od := panel.get_node("Od")
	page.rate_requested.connect(func(value: float) -> void: rates.append(value))
	page.od_requested.connect(func(value: float, _auto: bool) -> void: ods.append(value))
	await process_frame
	_key(KEY_F4, true)
	_check(page.speed.get_node("%Value").text == "9" and page.get_node("Surface/Bars/Footer/Speed/Hint").visible,
		"Shift cannot bypass the fine switch while closed")
	_key(KEY_F3, true)
	page.get_node("Surface/Bars/Footer/Speed").pressed.emit()
	await process_frame
	await process_frame
	_check(panel.is_visible_in_tree() and page.speed.visible and rate.slider.min_value == 0.1 and
		rate.slider.max_value == 3.0 and rate.slider.step == 0.05, "Song speed range")
	_check(page.get_node("Surface/Bars/Footer/Speed").active and
		not page.get_node("Surface/Bars/Footer/Speed/Hint").visible, "Opening highlights speed and hides the hint")
	var locale := TranslationServer.get_locale()
	for language in ["en", "zh_CN"]:
		TranslationServer.set_locale(language)
		await process_frame
		await process_frame
		var track: Rect2 = page.speed.get_node("%Fine").get_global_rect()
		var playback: Rect2 = rate.slider.get_global_rect()
		var timing: Rect2 = od.slider.get_global_rect()
		_check(playback.size == timing.size and playback.position.y == timing.position.y and
			playback.end.x < timing.position.x and track.end.y < playback.position.y and
			track.size.x > playback.size.x and track.size.y >= 48, language + " full ruler and two lower tracks")
		for setting in [rate, od]:
			var title: Label = setting.get_node("Title")
			var reset: Button = setting.get_node("Reset")
			_check(not reset.visible and title.get_global_rect().end.x <= reset.global_position.x and
				setting.slider.size.y >= 48, language + " no reset button at defaults and no overlap")
	TranslationServer.set_locale(locale)
	await process_frame
	var speed := page.speed.get_node("%Value") as LineEdit
	var rail := page.speed.get_node("%Fine") as HSlider
	_key(KEY_F4)
	_check(speed.text == "9" and panel.is_visible_in_tree(), "Panel uses the displayed scroll keys")
	_key(KEY_F3)
	_key(KEY_MINUS)
	_check(speed.text == "7", "Main keyboard minus slows the scroll")
	_key(KEY_EQUAL, true)
	_check(speed.text == "8" and panel.is_visible_in_tree(), "Scroll keys stay local")
	page.shortcuts.values.faster = [KEY_Y]
	_key(KEY_Y)
	_check(speed.text == "9", "Panel follows a rebound scroll key")
	page.shortcuts.values.faster = [KEY_F4]
	_key(KEY_F3, true)
	_key(KEY_UP, false, true)
	_key(KEY_UP, false, false, true)
	_check(rates.size() == 2 and is_equal_approx(page._rate, 1.1), "Rate hotkey and repeat apply once each")
	page.shortcuts.values.rate_down = [KEY_U]
	_key(KEY_U)
	_key(KEY_DOWN)
	_check(is_equal_approx(page._rate, 1.0), "Bound rate key and down arrow")
	var target := panel.get_node("Bpm/Target") as LineEdit
	var bpm := target.text.to_float()
	_key(KEY_RIGHT, false, true)
	_check(bpm > 0 and is_equal_approx(target.text.to_float(), bpm + 1), "Precise BPM step")
	_key(KEY_LEFT, false, true)
	_check(is_equal_approx(page._rate, 1.0), "BPM step back")
	_key(KEY_DOWN, true)
	_check(ods.size() == 1 and is_equal_approx(od.slider.value, 8.9), "Shift adjusts OD")
	_click(od.get_node("Reset"))
	page.popups.show_od({"od": 9.0, "automatic": true, "label": "Fixed", "uses_od": false})
	_key(KEY_UP, true)
	_check(ods.size() == 2 and od.slider.value == 9, "Locked OD ignores keys")
	page.set_judgement(judge.model.Selection())
	rates.clear()
	ods.clear()
	speed.grab_focus()
	_key(KEY_F4)
	_key(KEY_UP, false, true)
	_check(speed.text == "8" and rates.is_empty(), "Text editing keeps keyboard focus")
	speed.release_focus()
	var at := _move_slider(rail, 0.7)
	_check(speed.text.is_valid_int() and speed.text.to_int() > 8 and page._rate == 1.0,
		"Normal drag updates just the scroll speed in whole steps")
	_mouse(at, false)
	speed.grab_focus()
	speed.text = "34.64"
	_key(KEY_ENTER)
	_check(speed.text == "34.64" and rail.value == 34.64, "Typed speed is precise")
	_click(page.speed.get_node("%Micro"))
	speed.grab_focus()
	speed.text = "34.64"
	_key(KEY_ENTER)
	_check(speed.text == "34.64", "Fine mode accepts hundredths")
	_click(page.speed.get_node("%Micro"))
	_check(speed.text == "34.64" and rail.value == 34.64, "Step switch preserves speed")
	_click(page.speed.get_node("%Less"))
	_check(speed.text == "34", "No fractional remainder in normal mode")
	speed.grab_focus()
	speed.text = "8"
	_key(KEY_ENTER)
	_check(od.slider.value == 9 and od.get_node("Reset").disabled, "Automatic OD follows chart")
	at = _move_slider(rate.slider, 0.8)
	_key(KEY_ESCAPE)
	_mouse(at, false)
	page.get_node("Surface/Bars/Footer/Speed").pressed.emit()
	await process_frame
	_check(rates.is_empty() and rate.slider.value == 1.0 and rate.get_node("Entry").text == "1.0×",
		"Esc cancels pending drag")
	_drag(rate.slider, 1.0, rates)
	_check(page._rate == 3.0 and mods.summary().rate_key == "double-time", "3x uses DT")
	_check(rate.get_node("Reset").visible and not od.get_node("Reset").visible, "Only playback changed")
	rates.clear()
	_drag(rate.slider, 0.0, rates)
	_check(page._rate == 0.1 and mods.summary().rate_key == "half-time", "0.1x uses HT")
	var typed := rate.get_node("Entry") as LineEdit
	typed.grab_focus()
	typed.text = "1.27×"
	_key(KEY_ENTER)
	_check(is_equal_approx(page._rate, 1.25) and typed.text == "1.25×", "Typed rate snaps to 0.05")
	_click(rate.get_node("Reset"))
	_check(page._rate == 1.0 and mods.summary().rate_key == "" and not rate.get_node("Reset").visible,
		"Restore normal playback")
	_drag(od.slider, 0.0, ods)
	_check(judge.model.Selection().od == 0 and not judge.model.Selection().automatic and
		od.get_node("Reset").visible, "OD zero pins the rule")
	var entry := od.get_node("Entry") as LineEdit
	entry.grab_focus()
	entry.text = "8.6"
	_key(KEY_ENTER)
	_check(is_equal_approx(judge.model.Selection().od, 8.6) and panel.is_visible_in_tree(), "Type OD without launching")
	_click(od.get_node("Reset"))
	_check(judge.model.Selection().automatic and od.slider.value == 9 and not od.get_node("Reset").visible,
		"Return to automatic OD")
	_click(page.speed.get_node("%Micro"))
	_key(KEY_KP_ADD)
	_check(page.speed.get_node("%Value").text == "8.01", "Fine adjustment")
	var units := page.speed.get_node("%Unit") as OptionButton
	_check(units.item_count == 6, "All game units available")
	_click(units)
	await process_frame
	var menu := units.get_popup()
	_check(menu.visible and menu.position.y + menu.size.y < units.global_position.y,
		"Menu opens above the speed control")
	var etterna := Vector2(menu.position) + Vector2(menu.size) * Vector2(0.5, 1.5 / menu.item_count)
	_mouse(etterna, true)
	_mouse(etterna, false)
	await process_frame
	_check(units.selected == 1 and speed.text.contains("C"), "Etterna menu selection")
	for i in range(2, units.item_count):
		units.item_selected.emit(i)
		_check(units.selected == i and is_equal_approx(rail.value, 8.01), "Changing units preserves speed")
	units.item_selected.emit(0)
	_check(speed.text == "8.01", "Switching back preserves fine speed")
	units.item_selected.emit(1)
	speed.grab_focus()
	speed.text = "C600"
	_key(KEY_ENTER)
	_check(speed.text == "C600", "Etterna input")
	_click(page.speed.get_node("%Micro"))
	_click(page.speed.get_node("%More"))
	_check(speed.text == "C610", "Etterna coarse button")
	units.item_selected.emit(2)
	speed.grab_focus()
	speed.text = "32.6"
	_key(KEY_ENTER)
	_check(speed.text == "32.6", "Quaver precise input")
	_click(page.speed.get_node("%Micro"))
	_click(page.speed.get_node("%Less"))
	_check(speed.text == "32.5", "Quaver fine button")
	units.item_selected.emit(4)
	speed.grab_focus()
	speed.text = "450 ms"
	_key(KEY_ENTER)
	var before := rail.value
	_click(page.speed.get_node("%More"))
	_check(speed.text == "449" and rail.value > before, "BMS accelerates by reducing visible time")
	units.item_selected.emit(5)
	speed.grab_focus()
	speed.text = "GN270"
	_key(KEY_ENTER)
	_check(speed.text == "270" and is_equal_approx(rail.value, before), "IIDX green number")
	units.item_selected.emit(0)
	var field: Control = page.info.get_node("Scores/Keys/Lanes")
	for text in ["GN270", "450 ms", "201%", "Etterna C837.5", "Quaver 28.600625"]:
		speed.grab_focus()
		speed.text = text
		_key(KEY_ENTER)
		_check(units.selected == 0 and absf(field.window_ms - 450.0) < 0.000001, "Auto-detect " + text)
	_click(units)
	await process_frame
	_check(menu.get_item_text(5).contains("GN270") and menu.get_item_text(4).contains("450 ms"), "Live conversion list")
	menu.hide()
	page.rate_requested.emit(1.5)
	_check(absf(field.window_ms - 675.0) < 0.000001, "Playback rate preserves wall-clock travel")
	mods.model.ToggleMod("wind-up")
	page.show_mods(mods.summary())
	_check(not rate.slider.editable and not rate.get_node("Entry").editable and rate.get_node("Reset").disabled,
		"Dynamic mod keeps control of speed")
	rates.clear()
	_key(KEY_UP, false, true)
	_check(rates.is_empty(), "Dynamic rate ignores shortcuts")
	_key(KEY_ESCAPE)
	_check(not page.popups.visible and page.can_process() and not page.get_node("Surface/Bars/Footer/Speed").active,
		"Close without changing selection")
	print("Quick adjustments: %d errors" % errors)
	quit(errors)
