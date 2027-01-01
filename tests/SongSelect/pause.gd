extends SceneTree
## Exercise the actual pause controls with in-memory settings and no audio device.

var _errors := 0
var _saved := 0
var _retries := 0
var _mix_edits: Array[Vector2i] = []

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, what: String) -> void:
	if not ok:
		_errors += 1
		push_error(what)

func _mouse(control: Control, down: bool, fraction := 0.5) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.pressed = down
	event.position = control.get_global_transform_with_canvas() * (control.size * Vector2(fraction, 0.5))
	root.push_input(event, true)

func _click(control: Control, fraction := 0.5) -> void:
	_mouse(control, true, fraction)
	_mouse(control, false, fraction)

func _back() -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_XBUTTON1
	for pressed in [true, false]:
		event.pressed = pressed
		root.push_input(event, true)

func _check_dim(menu: Control) -> void:
	var dim: Control = menu.get_node("%Dim")
	var slider: HSlider = dim.get_node("Slider")
	var preview := dim.get_node("Row/Trailing/Preview")
	_check(preview.get_node("Cover").texture == menu.get_node("Backdrop").texture, "preview uses the current cover")
	_check(slider.value == menu.visuals.dim and dim.get_node("Row/Value").text == "70%", "opening reads gameplay dim")
	menu.visuals.set_gameplay(false, menu.visuals.dim)
	menu.visuals.set_menu_dim(29)
	_mouse(slider, true, 0.01)
	_check(menu.visuals.dim == 0 and dim.get_node("Row/Less").disabled, "undimmed cover")
	var move := InputEventMouseMotion.new()
	move.button_mask = MOUSE_BUTTON_MASK_LEFT
	move.position = slider.get_global_transform_with_canvas() * (slider.size * Vector2(0.99, 0.5))
	root.push_input(move, true)
	_check(preview.get_node("Shade").color.a == 1.0 and dim.get_node("Row/More").disabled, "preview before release")
	_mouse(slider, false, 0.99)
	_click(dim.get_node("Row/Less"))
	_check(menu.visuals.dim == 99 and dim.get_node("Row/Value").text == "99%", "one-percent dim step")
	_check(not menu.visuals.storyboard and menu.visuals.menu_dim == 29, "preserve other visual preferences")

func _check_mixer(menu: Control) -> void:
	var mixer := menu.get_node("%Mixer")
	var mute := mixer.get_node("Master/Mute")
	var master := mixer.get_node("Master/Slider")
	_click(master, 0.5)
	_click(mute)
	_check(menu.volume.muted and menu.volume.gain == 0.5 and mute.glyph == "mute", "mute retains the slider")
	_click(mute)
	_check(not menu.volume.muted and menu.volume.gain == 0.5, "restore master level")
	_click(master, 0.0)
	_click(mute)
	_check(menu.volume.gain == menu.volume.DEFAULT_GAIN and mute.glyph == "volume", "restore from zero")
	menu.mix_changed.connect(func(music: int, hits: int): _mix_edits.append(Vector2i(music, hits)))
	var music := mixer.get_node("Music/Slider")
	_mouse(music, true, 0.5)
	_check(_mix_edits.is_empty() and mixer.get_node("Music/Value").text == "50%", "preview while dragging")
	_mouse(music, false, 0.5)
	_click(mixer.get_node("Hits/Slider"), 0.0)
	_click(mixer.get_node("Music/Reset"))
	_check(_mix_edits == [Vector2i(50, 100), Vector2i(50, 0), Vector2i(100, 0)], "independent channel commits and reset")

func _check_columns(jacket: Control, count: int) -> void:
	var row: HBoxContainer = jacket.get_node("Performance")
	var timeline: Control = jacket.get_node("Timeline")
	_check(row.size.x == timeline.size.x and row.get_rect().end.y < timeline.position.y,
		"statistics span the timeline without overlapping it")
	var width := row.size.x / count
	var index := 0
	for column: Control in row.get_children():
		if not column.visible:
			continue
		_check(absf(column.get_rect().get_center().x - width * (index + 0.5)) <= 1, "even column spacing")
		var caption: Label = column.get_node("Name")
		var value: Label = column.get_node("Value")
		_check(caption.get_rect().end.y <= value.position.y and value.get_rect().end.y <= row.size.y,
			"caption above value within the row")
		index += 1
	_check(index == count, "expected visible statistic count")

func _check_regrip(menu: Control, snapshot: Dictionary) -> void:
	var profile := preload("res://app/shortcuts.gd").new()
	profile.values["7K"][1] = KEY_Q
	profile.values.retry[0] = KEY_F8
	menu.bind_keys(profile)
	root.size = Vector2i(1280, 720)
	TranslationServer.set_locale("ja")
	menu.fit_safe_area(Vector2(92, 57), Vector2(70, 50))
	snapshot.regrip = (1 << 1) | (1 << 3)
	snapshot.pauses_left = 0
	snapshot.merge({"accuracy": 100.0, "combo": 123456, "miss": 1234, "pauses": 10, "retries": 100})
	snapshot["from"] = 2000
	snapshot["to"] = 6000
	menu.present(snapshot, null, 3500, "", false)
	for i in 4:
		await process_frame
	_check_columns(menu.get_node("%Jacket"), 5)
	var keys: Control = menu.get_node("%Regrip")
	var slider: Control = menu.get_node("%CountIn")
	var limit: Label = menu.get_node("%Limit")
	_check(menu.get_node("%Retry").key == tr("play.hold_key") % "F8", "translated shortcut keeps the remapped retry key")
	_check(keys.visible and keys.accessibility_name == "Q  SPACE", "regrip follows the remapped 7K lanes")
	_check(limit.visible and limit.text.ends_with("0"), "show exhausted pause allowance")
	_check(menu.get_node("%Jacket/Timeline/Times/Range").visible, "show active practice range")
	_check(menu.get_node("%Stamp").get_global_rect().end.y < menu.get_node("%Continue").global_position.y,
		"safe area keeps the lettering above the menu")
	var tune: BaseButton = menu.get_node("%Tune")
	var edit: BaseButton = menu.get_node("%EditHud")
	_check(menu.get_node("%Return").get_global_rect().end.y < tune.global_position.y,
		"all four actions fit above adjustments")
	_check(tune.is_visible_in_tree() and tune.caption == "settings.title" and not edit.is_visible_in_tree(),
		"one settings entry keeps layout editing out of the main menu")
	var bounds := tune.get_global_rect()
	_click(tune, 0.15)
	await process_frame
	await process_frame
	_check(tune.get_global_rect() == bounds and edit.is_visible_in_tree(), "open settings in place")
	_check(keys.get_global_rect().end.y < menu.get_node("%Dock/Sheet/Surface").global_position.y,
		"held lanes fit above adjustments")
	_check(slider.get_node("Row").get_global_rect().end.x <= menu.get_node("%Dock").get_global_rect().end.x,
		"localized preparation controls fit inside the safe area")
	var offset: Button = menu.get_node("%Offset")
	_check(menu.get_node("%Dim").get_global_rect().end.y < edit.global_position.y and
		edit.get_global_rect().end.y <= offset.global_position.y and
		menu.get_node("%Dock").get_global_rect().encloses(offset.get_global_rect()),
		"layout and offset links fit below the last slider in the safe area")
	_click(menu.get_node("%Close"))
	_check(menu.get_node("%Jacket").is_visible_in_tree() and not slider.is_visible_in_tree()
		and not edit.is_visible_in_tree() and not tune.button_pressed, "close restores credits and hides settings")

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	var scene := preload("res://dev/pause_preview.tscn").instantiate()
	root.add_child(scene)
	var menu := scene.get_node("PauseMenu")
	var slider: HSlider = menu.get_node("%CountIn")
	menu.preparation_changed.connect(func(ms: int) -> void: _saved = ms)
	menu.retry_requested.connect(func() -> void: _retries += 1)
	await process_frame
	await process_frame
	_check(not menu.has_node("Skin") and menu.get_node("Backdrop").texture != null, "pause uses only the chart cover")
	_check(slider.value == 1500 and _saved == 0, "opening does not edit the delay")
	_check(not menu.get_node("%Hint").visible, "no regrip tip without a held note")
	var jacket := menu.get_node("%Jacket")
	var stats := jacket.get_node("Performance")
	for name in ["Accuracy", "Combo", "Misses", "Pauses", "Retries"]:
		var label: Label = stats.get_node(name + "/Name")
		_check(label.tr(label.text) == name, "English pause statistic in Chinese UI: " + name)
	_check_columns(jacket, 5)
	_check(jacket.get_node("Credits/Artist").size.x > 0 and jacket.get_node("Credits/Difficulty").size.x > 0,
		"first layout has room for both artist and difficulty")
	_check(stats.get_node("Accuracy/Value").text == "98.47%" and stats.get_node("Combo/Value").text == "236×"
		and stats.get_node("Misses/Value").text == "2" and stats.get_node("Pauses/Value").text == "1"
		and stats.get_node("Retries/Value").text == "3", "frozen accuracy, combo, misses, pauses and retries")
	_check(jacket.get_node("Timeline/Times/Percent").text == "40.5%" and not menu.get_node("%Limit").visible,
		"chart progress, no unlimited pause counter")
	var resume_rect: Rect2 = menu.get_node("%Continue").get_global_rect()
	_check(jacket.is_visible_in_tree() and not slider.is_visible_in_tree(), "keep tuning out of the default menu")
	_click(menu.get_node("%Retry"), 0.98)
	_check(_retries == 0, "the artwork beside Retry is not a button")
	_click(menu.get_node("%Retry"), 0.23)
	_check(_retries == 1, "retry responds on the caption")
	menu.show_speed()
	_check(menu.get_node("%SpeedHint").visible and not slider.is_visible_in_tree(), "speed hints do not open adjustments")
	_click(menu.get_node("%Tune"), 0.78)
	await process_frame
	_check(slider.is_visible_in_tree() and not jacket.is_visible_in_tree() and not menu.get_node("%SpeedHint").visible,
		"adjustments replace the track information")
	_check(menu.get_node("%Continue").get_global_rect() == resume_rect, "adjustments do not move the menu")
	_check_dim(menu)
	_check_mixer(menu)
	_click(slider, 0.99)
	_check(_saved == 5000 and slider.get_node("Row/More").disabled, "upper limit")
	_click(slider.get_node("Row/Less"))
	_check(_saved == 4500, "half-second step")
	_mouse(slider, true, 0.85)
	var move := InputEventMouseMotion.new()
	move.button_mask = MOUSE_BUTTON_MASK_LEFT
	move.position = slider.get_global_transform_with_canvas() * (slider.size * Vector2(0.01, 0.5))
	root.push_input(move, true)
	_mouse(slider, false, 0.01)
	_check(_saved == 500 and slider.get_node("Row/Less").disabled, "drag to lower limit")
	_click(slider.get_node("Row/Trailing/Reset"))
	_check(_saved == 1500, "restore default")
	slider.grab_focus()
	var arrow := InputEventKey.new()
	arrow.pressed = true
	arrow.keycode = KEY_RIGHT
	_check(not menu.navigate(arrow) and slider.has_focus(), "horizontal arrows stay on the slider")
	arrow.keycode = KEY_DOWN
	_check(menu.navigate(arrow) and menu.get_node("%Continue").has_focus(), "down returns to the menu")
	var speed := menu.get_node("%Speed")
	_click(speed.get_node("%More"))
	_check(speed.get_node("%Value").text == "9" and speed.get_node("%Fine").value == 9, "shared scroll control")
	var unit := speed.get_node("%Unit") as OptionButton
	_click(unit)
	await process_frame
	_check(unit.get_popup().visible and unit.selected == 0, "Opening the list does not select on release")
	var popup := unit.get_popup()
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		event.position = Vector2(popup.position) + Vector2(popup.size) * Vector2(0.5, 3.5 / popup.item_count)
		root.push_input(event, true)
	await process_frame
	_check(speed.get_node("%Value").text == "≈70.9%", "Pause converts Mania to Interlude")
	var panel := scene.get_node("OffsetPanel")
	_click(menu.get_node("%Offset"))
	await process_frame
	_check(panel.visible and not menu.can_process() and panel.get_node("%Suggest").visible, "Pause shows a correction")
	_click(panel.get_node("%Suggest"))
	_check(panel.get_node("%Total").text == "+14 ms", "Preview suggested offset")
	_click(panel.get_node("%Apply"))
	_check(not panel.visible and menu.can_process() and menu.get_node("%Offset/Value").text == "+14 ms",
		"applied offset is visible in settings")
	_click(menu.get_node("%Offset"))
	_back()
	_check(not panel.visible and menu.can_process(), "Mouse back dismisses only the offset panel")
	var picker: Control = menu.skin_picker
	_click(menu.get_node("%Options"))
	await process_frame
	_check(picker.visible and not menu.get_node("%Body").is_visible_in_tree(), "hide pause artwork behind the picker")
	var list: ItemList = picker.list
	_check(picker.preview.is_visible_in_tree() and picker.display.is_visible_in_tree(), "shared preview and covers")
	_click(picker.display.get_node("Tilt"), 0.65)
	_click(picker.display.get_node("Top"), 0.27)
	_click(picker.display.get_node("Cut"), 0.3)
	var edits: Dictionary = picker.display.values()
	_check(edits.tilt > 0 and edits.top > 0 and edits.cut > 0 and not picker.get_node("%Apply").disabled, "apply layout without switching")
	list.select(1)
	list.item_selected.emit(1)
	_check(picker.display.values() == edits, "keep adjustments while browsing")
	_click(picker.get_node("%Apply"))
	_check(not picker.visible and speed.is_visible_in_tree() and menu.get_node("%Stamp").is_visible_in_tree(), "return to pause after apply")
	_click(menu.get_node("%Options"))
	await process_frame
	_check(list.is_selected(1) and picker.get_node("%Apply").disabled and picker.display.values() == edits, "active skin restored")
	picker.display.get_node("Bottom").value = 44
	_back()
	_check(not picker.visible and menu.visible, "Mouse back dismisses only the skin picker")
	_click(menu.get_node("%Options"))
	await process_frame
	_check(picker.display.values() == edits, "cancel discards cover changes")
	_click(picker.get_node("%Back"))
	_check(not picker.preview.is_processing(), "release hidden pause preview")
	menu.dismiss()
	_check(menu.get_node("Backdrop").texture == null and
		menu.get_node("%Dim/Row/Trailing/Preview/Cover").texture == null, "release cover and preview")
	var snapshot := {"title": "Test", "artist": "", "keys": 7, "version": "Expert", "watch": true,
		"player": "Player", "automatic": false, "at": -500, "end": 12000}
	menu.present(snapshot, null, 2500, "", false)
	await process_frame
	await process_frame
	_check_columns(jacket, 3)
	_check(not stats.get_node("Pauses").visible and not stats.get_node("Retries").visible
		and jacket.get_node("Timeline/Times/Percent").text == "0.0%", "replay hides pauses and retries and clamps the intro to zero")
	_check(menu.get_node("%Dim/Slider").value == 99, "reopening pause keeps dim")
	_check(not menu.get_node("%Offset").visible, "Replay hides offset control")
	_click(menu.get_node("%Tune"))
	_check(menu.get_node("%EditHud").is_visible_in_tree(), "replay settings retain layout editing")
	_check(menu.get_node("%Speed").is_visible_in_tree() and not slider.is_visible_in_tree(),
		"replay can adjust speed but resumes immediately without preparation time")
	_check(menu.get_node("%Options").caption == "studio.speed" and slider.value == 2500 and _saved == 1500,
		"replay and saved duration")
	snapshot.watch = false
	snapshot.holding = true
	snapshot.title = "Waterfall (Extended Mix) Another Very Long Song Title Test"
	menu.present(snapshot, null, 1500, "", false)
	_check(menu.get_node("%Preparation").visible and not slider.is_visible_in_tree(), "New manual pause starts with the credits")
	await process_frame
	var title: Label = menu.get_node("%Jacket/Title")
	_check(title.get_visible_line_count() == 2, "wrap long titles")
	_check(menu.get_node("%Hint").visible, "prompt to regrip a held note")
	await _check_regrip(menu, snapshot)
	snapshot.holding = false
	snapshot.automatic = true
	snapshot.watch = true
	menu.present(snapshot, null, 1500, "studio.interrupted", false)
	_check(menu.get_node("%Options").caption == "studio.speed" and menu.get_node("%Hint").visible and
		not menu.get_node("%Preparation").visible, "autoplay offers playback controls and shows interruptions")
	_check(not menu.get_node("%Regrip").visible and menu.get_node("%Regrip").accessibility_name.is_empty(),
		"automation clears the last manual hold hint")
	scene.get_node("Offsets").round_chart({"match": true})
	_check(not menu.get_node("%Offset").visible, "Online matches hide offset control")
	print("Pause controls: ", _errors, " errors")
	quit(int(_errors != 0))
