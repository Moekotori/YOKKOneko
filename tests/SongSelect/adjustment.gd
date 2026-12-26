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

func _key(code: Key, shift := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.shift_pressed = shift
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
	_check(page.speed.get_node("%Value").text == "8.01" and page.get_node("Surface/Bars/Footer/Speed/Hint").visible,
		"Keyboard feedback while closed")
	_key(KEY_F3, true)
	page.get_node("Surface/Bars/Footer/Speed").pressed.emit()
	await process_frame
	await process_frame
	_check(panel.is_visible_in_tree() and page.speed.visible and rate.slider.min_value == 0.1 and
		rate.slider.max_value == 3.0 and rate.slider.step == 0.1, "Song speed range")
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
	var at := _move_slider(page.speed.get_node("%Fine"), 0.7)
	_check(speed.text.to_float() > 8 and page._rate == 1.0, "Scroll drag updates just the scroll speed live")
	_mouse(at, false)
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
	_check(is_equal_approx(page._rate, 1.3) and typed.text == "1.3×", "Typed rate snaps to one tenth")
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
	_click(page.speed.get_node("%More"))
	_check(page.speed.get_node("%Value").text == "8.01", "Fine adjustment")
	var units := page.speed.get_node("%Unit") as TabBar
	var etterna := units.global_position + units.get_tab_rect(1).get_center()
	_mouse(etterna, true)
	_mouse(etterna, false)
	_check(units.current_tab == 1 and speed.text.begins_with("C"), "Direct Etterna unit selection")
	speed.grab_focus()
	speed.text = "C600"
	_key(KEY_ENTER)
	_check(speed.text == "C600", "Etterna input")
	mods.model.ToggleMod("wind-up")
	page.show_mods(mods.summary())
	_check(not rate.slider.editable and not rate.get_node("Entry").editable and rate.get_node("Reset").disabled,
		"Dynamic mod keeps control of speed")
	_key(KEY_ESCAPE)
	_check(not page.popups.visible and page.can_process() and not page.get_node("Surface/Bars/Footer/Speed").active,
		"Close without changing selection")
	print("Quick adjustments: %d errors" % errors)
	quit(errors)
