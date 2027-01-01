extends SceneTree
## Exercise the real controls without starting the player or saving preferences.
var drawer: Control
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	root.size = Vector2i(1280, 720)
	drawer = load("res://pages/settings/drawer.tscn").instantiate()
	drawer.hide()
	root.add_child(drawer)
	await process_frame
	# Opening with animations off also covers immediate scroll/selection updates.
	drawer.open(0.55, false, false, true, 0.68, 0.68, 0.55)
	await process_frame
	var list := drawer.get_node("%Scroll") as ScrollContainer
	var tabs := drawer.get_node("%Tabs") as HBoxContainer
	var search := drawer.get_node("%Search") as LineEdit
	_expect(search.has_focus(), "Search on open")
	var number := drawer.get_node("%Level") as LineEdit
	var gain := drawer.get_node("%Gain") as HSlider
	var count := drawer.get_node("%ChangedMark") as Label
	var previous_count := count.text.to_int()
	drawer.tuning.write({"song": -12}, "sample")
	_mouse("%EditOffset")
	await process_frame
	_expect(drawer.editing_keys and not drawer._editor.get_node("%Song").visible, "Home edits global offsets")
	_key(KEY_RIGHT)
	_key(KEY_PAGEDOWN)
	_key(KEY_LEFT)
	_key(KEY_ENTER)
	await process_frame
	_expect(not drawer.editing_keys and drawer.tuning.value("global") == 1 and drawer.tuning.value("visual") == -1,
			"Apply judgement and visual offsets together")
	_expect(count.text.to_int() == previous_count + 1, "Offsets count as one edited setting")
	_mouse("%OffsetRow/Restore")
	await process_frame
	_expect(drawer.tuning.value("global") == 0 and drawer.tuning.value("visual") == 0
			and drawer.tuning.value("song", "sample") == -12, "Restore leaves difficulty overrides intact")
	search.grab_focus()
	_button("%Level", true)
	await process_frame
	_button("%Level", false)
	await _type_number("73")
	_expect(number.text == "73" and search.text.is_empty(), "Typing replaces the percentage")
	_key(KEY_ENTER)
	_expect(gain.value == 73 and number.text == "73%", "Confirm volume")
	_expect(count.visible and count.text.to_int() == previous_count + 1, "Edited reflects the new override")
	_mouse("%Level")
	await _type_number("23")
	_key(KEY_ESCAPE)
	_expect(drawer.visible and gain.value == 73 and number.text == "73%", "Cancel only the edit")
	_mouse("%Level")
	await _type_number("999")
	_key(KEY_ENTER)
	_expect(gain.value == 73 and number.text == "73%", "Reject out-of-range volume")
	_mouse("%Volume/Restore")
	_expect(gain.value == 55 and number.text == "55%", "Restore refreshes the percentage")
	_expect(count.text.to_int() == previous_count, "Edited reflects the restore")
	_mouse("%Gain", MOUSE_BUTTON_WHEEL_DOWN)
	var middle := list.scroll_vertical
	_expect(middle > 0 and tabs.get_child(1).button_pressed, "First wheel step selects Display")
	await process_frame
	_mouse("%Motion", MOUSE_BUTTON_WHEEL_DOWN)
	await process_frame
	# Display now spans more than one viewport. Keep the intermediate rows
	# accessible, then use the category shortcut to reach Appearance.
	_expect(list.scroll_vertical > middle and tabs.get_child(1).button_pressed, "Scroll inside Display")
	_key(KEY_3, 0, true)
	await process_frame
	var appearance := list.scroll_vertical
	_expect(appearance > middle and tabs.get_child(2).button_pressed, "Ctrl+3 selects Appearance")
	_mouse("%ScaleSlider", MOUSE_BUTTON_WHEEL_DOWN)
	await process_frame
	_expect(list.scroll_vertical > appearance and tabs.get_child(3).button_pressed, "Wheel reaches Keyboard")
	_mouse("%EditKeys", MOUSE_BUTTON_WHEEL_UP)
	await process_frame
	_expect(list.scroll_vertical == appearance and tabs.get_child(2).button_pressed, "Wheel returns to the same stop")
	_expect(search.get_global_rect().position.y >= 0, "Pinned search")
	_mouse("%ScaleLevel")
	await _type_number("32")
	_key(KEY_ENTER)
	_expect(drawer.get_node("%ScaleSlider").value == 68, "Reject values below the mascot minimum")
	_mouse("%ScaleLevel")
	await _type_number("84")
	_key(KEY_ENTER)
	_expect(drawer.get_node("%ScaleSlider").value == 84, "Confirm mascot size")
	_mouse("%ScaleRow/Restore")
	_expect(drawer.get_node("%ScaleLevel").text == "68%", "Restore mascot size")
	_button("%ScaleSlider", true)
	_expect(drawer.material.get_shader_parameter("preview") == 1.0, "Clear the stage when sizing")
	_button("%ScaleSlider", false)
	_expect(drawer.material.get_shader_parameter("preview") == 0.0, "Restore stage shading on release")
	if drawer.get_node("%ScaleRow/Restore").visible:
		_mouse("%ScaleRow/Restore")
	_mouse("%Tabs/Keyboard")
	await process_frame
	var edit_keys := drawer.get_node("%EditKeys") as Button
	var bindings := drawer.get_node("%Bindings") as VBoxContainer
	for row: HBoxContainer in bindings.get_children():
		var lanes: PackedInt32Array = drawer.shortcuts.lanes(row.get_child_count() - 1)
		for i in lanes.size():
			var cap := row.get_child(i + 1) as Button
			_expect(cap.text == drawer.shortcuts.caption(lanes[i]), "Key preview reflects the profile")
			_expect(bindings.get_global_rect().encloses(cap.get_global_rect()), "Key preview fits")
	var actions := drawer.get_node("%KeyRow/Actions") as GridContainer
	for action: HBoxContainer in actions.get_children():
		var id := (action.get_child(0) as Label).text.trim_prefix("keys.")
		var key := action.get_child(1) as Button
		_expect(key.text == drawer.shortcuts.label(id), "Common action follows the saved profile")
		_expect(list.get_global_rect().encloses(key.get_global_rect()), "Action preview fits")
	_expect(tabs.get_child(3).button_pressed and list.get_global_rect().encloses(edit_keys.get_global_rect())
			and list.get_global_rect().encloses(drawer.get_node("%EditJudgement").get_global_rect()),
			"Keyboard and judgement controls visible together")
	var origin := list.scroll_vertical
	search.grab_focus()
	_expect(search.find_next_valid_focus() == edit_keys, "Tab targets the current category")
	search.text = "volume"
	search.text_changed.emit(search.text)
	_expect(search.find_next_valid_focus() == drawer.get_node("%Gain"), "Tab to search result")
	await process_frame
	_key(KEY_ENTER)
	_expect(gain.has_focus(), "Enter focuses the first result without activating it")
	_key(KEY_RIGHT)
	_expect(gain.value == 56, "Horizontal arrows still adjust the slider")
	_key(KEY_LEFT)
	_key(KEY_DOWN)
	_expect(search.has_focus(), "Down past the final result returns to search")
	_key(KEY_UP)
	_expect(gain.has_focus(), "Up also enters a result")
	_key(KEY_ESCAPE)
	_expect(search.has_focus(), "Escape leaves the filtered field and returns focus to search")
	await process_frame
	await process_frame
	_expect(list.scroll_vertical == origin and tabs.get_child(3).button_pressed,
			"Clearing a temporary query returns to the prior category")
	_key(KEY_DOWN)
	_expect(edit_keys.has_focus(), "Down enters the current category")
	_key(KEY_UP)
	_expect(drawer.get_node("%ScaleSlider").has_focus() and tabs.get_child(2).button_pressed,
			"Up follows the visible rows across categories")
	# ScrollContainer repositions its children on the next layout pass.
	await process_frame
	var before_filter := list.scroll_vertical
	_expect(before_filter < origin and list.get_global_rect().encloses(drawer.get_node("%ScaleRow").get_global_rect()),
			"Focus reveals the previous field")
	search.grab_focus()
	search.text = "volume"
	search.text_changed.emit(search.text)
	await process_frame
	_key(KEY_ESCAPE)
	await process_frame
	await process_frame
	_expect(tabs.get_child(2).button_pressed and list.scroll_vertical == before_filter,
			"Preserve a keyboard-selected category independently of the scroll offset")
	drawer.get_node("%ScaleSlider").grab_focus()
	_key(KEY_UP)
	_key(KEY_UP)
	_expect(drawer.get_node("%LaneWidth/Slider").has_focus(), "Keyboard reaches lane width")
	_key(KEY_UP)
	_expect(drawer.get_node("%HitLine/Slider").has_focus(), "Keyboard reaches hit line")
	_key(KEY_UP)
	_expect(drawer.get_node("%EditHud").has_focus(), "Keyboard reaches the HUD editor")
	_key(KEY_UP)
	_expect(drawer.get_node("%DimSlider").has_focus(), "Keyboard navigation skips unavailable skins")
	_key(KEY_UP)
	_expect(drawer.get_node("%BackgroundVideo").has_focus(), "Keyboard navigation reaches background video")
	_key(KEY_UP)
	_expect(drawer.get_node("%Storyboard").has_focus(), "Keyboard navigation reaches storyboard")
	_key(KEY_UP)
	_expect(drawer.get_node("%Motion").has_focus(), "Keyboard navigation reaches motion")
	_key(KEY_UP)
	var focus_pause := drawer.get_node("%FocusPause") as CheckButton
	_expect(focus_pause.has_focus() and not focus_pause.button_pressed, "Continue in the background by default")
	await process_frame
	_mouse("%FocusPause")
	_expect(drawer.tuning.pause_on_focus_loss and count.text.to_int() == previous_count + 1, "Enable focus pause")
	search.grab_focus()
	search.text = "失焦 pause"
	search.text_changed.emit(search.text)
	await process_frame
	_expect(focus_pause.is_visible_in_tree() and search.find_next_valid_focus() == focus_pause, "Find focus pause")
	_mouse("%FocusPause/Restore")
	_expect(not drawer.tuning.pause_on_focus_loss and count.text.to_int() == previous_count, "Restore focus pause")
	search.grab_focus()
	search.text = "audio asio"
	search.text_changed.emit(search.text)
	await process_frame
	_expect(drawer.get_node("%Output").is_visible_in_tree(), "Multi-term search")
	_expect(not drawer.get_node("%Mute").is_visible_in_tree(), "Unrelated rows hidden")
	if OS.has_feature("windows"):
		search.text = "osu! sync"
		search.text_changed.emit(search.text)
		await process_frame
		_expect(drawer.get_node("%SyncOpen").is_visible_in_tree() and drawer.get_node("%OsuSync").is_visible_in_tree(),
			"Search and header both expose osu! sync")
	_mouse("%Tabs/Display")
	await process_frame
	await process_frame
	_expect(tabs.get_child(1).button_pressed and list.scroll_vertical == middle, "Jump from search")
	_expect(search.text.is_empty() and search.get_node("Icon").visible, "Search icon restored")

	_mouse("%Edited")
	await process_frame
	await process_frame
	_expect(drawer.get_node("%Motion/Restore").is_visible_in_tree(), "Changed preferences")
	_mouse("%Motion/Restore")
	await process_frame
	await process_frame
	_expect(drawer.get_node("%Motion").button_pressed, "Restore must not toggle the parent again")
	_expect(not drawer.get_node("%Motion").is_visible_in_tree(), "Restored row filtered out")
	_expect(drawer.get_node("%Empty/All").is_visible_in_tree(), "Return from empty changes")
	_mouse("%Empty/All")
	_expect(search.has_focus() and not drawer.get_node("%Edited").button_pressed, "Leave the changed filter")
	await create_timer(0.36).timeout
	_expect(tabs.get_child(1).button_pressed and list.scroll_vertical == middle,
			"Return from the final changed setting, including when motion is enabled")
	search.text = "no-such-option"
	search.text_changed.emit(search.text)
	await process_frame
	_expect(search.find_next_valid_focus() == drawer.get_node("%Empty/All"), "Tab from empty search")
	_key(KEY_3, 0, true)
	_key(KEY_4, 0, true)
	await create_timer(0.36).timeout
	_expect(list.scroll_vertical == origin and tabs.get_child(3).button_pressed,
			"Last shortcut while clearing a filter selects and scrolls to the same section")
	search.text = "no-such-option"
	search.text_changed.emit(search.text)
	await process_frame
	_mouse("%Empty/All")
	_expect(search.text.is_empty() and drawer.get_node("%Gain").is_visible_in_tree(), "Return to the full list")
	drawer.queue_free()
	await process_frame
	print("Settings drawer: %d errors" % errors)
	quit(1 if errors else 0)

func _mouse(path: String, button := MOUSE_BUTTON_LEFT) -> void:
	_button(path, true, button)
	_button(path, false, button)

func _button(path: String, down: bool, button := MOUSE_BUTTON_LEFT) -> void:
	var target := drawer.get_node(path) as Control
	var event := InputEventMouseButton.new()
	event.position = target.get_global_rect().get_center()
	event.button_index = button
	event.pressed = down
	root.push_input(event, true)

func _type_number(value: String) -> void:
	await process_frame
	for digit in value:
		_key(digit.unicode_at(0), digit.unicode_at(0))

func _key(code: Key, character := 0, ctrl := false) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.ctrl_pressed = ctrl
		event.unicode = character
		event.pressed = down
		root.push_input(event)

func _expect(ok: bool, description: String) -> void:
	if not ok:
		printerr(description)
		errors += 1
