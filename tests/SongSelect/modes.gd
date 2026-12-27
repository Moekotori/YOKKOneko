extends SceneTree
## Use viewport input so an obscured tile or a click leaking through the dialog fails the check.
var errors := 0
var chosen := -1

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		errors += 1

func _click(button: Control) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.position = button.get_global_rect().get_center()
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _press(code: Key, character := 0) -> void:
	var key := InputEventKey.new()
	key.keycode = code
	key.physical_keycode = code
	key.unicode = character
	key.pressed = true
	root.push_input(key, true)
	key.pressed = false
	root.push_input(key, true)

func _choose_keys(page: Control, keys: int) -> void:
	var button: BaseButton = page.bars.search.key_button
	_click(button)
	await process_frame
	for row: Button in page.popups.get_node("Keys").get_child(0).get_children():
		if row.text == button.items[keys]:
			_click(row)
			return
	_check(false, "Missing key choice %d" % keys)

func _check_common(mods: Control) -> void:
	var codes: Array[String] = []
	for tile in mods._buttons.values():
		if tile.is_visible_in_tree():
			codes.append(tile.code)
	_check(codes == ["HT", "DT", "NC", "EZ", "DA", "NF", "RD", "MR", "AD", "FI", "HD", "FL"],
		"the picker opens with three common Mods from each group")
	_check(mods.get_node("Body/Scope/Common").button_pressed, "common tab reflects the visible keys")

func _check_expansion(mods: Control) -> void:
	_check_common(mods)
	mods.search.grab_focus()
	_press(KEY_W, 119)
	_press(KEY_U, 117)
	await process_frame
	var ramp: BaseButton = mods._buttons["wind-up"]
	_check(ramp.is_visible_in_tree() and not ramp.disabled and mods.get_node("Body/Scope/All").button_pressed,
		"search includes Mods outside the common set")
	_press(KEY_ENTER)
	mods._clear_search()
	await process_frame
	_check_common(mods)
	_check(ramp.button_pressed and mods.summary().codes == "WU", "clearing search preserves hidden selections")
	_click(mods.get_node("Body/Footer/Tags").get_child(0))
	await process_frame
	_check(ramp.is_visible_in_tree() and mods.editor.sections.has("wind-up") and mods.editor.visible,
		"an active tag reveals the selected key and its options")
	_press(KEY_TAB)
	_check(root.gui_get_focus_owner() != null and mods.editor.is_ancestor_of(root.gui_get_focus_owner()),
		"Tab enters the open settings sheet")
	_check(ramp.get_focus_mode_with_override() == Control.FOCUS_NONE, "covered Mods cannot take focus")
	_press(KEY_ESCAPE)
	_check(ramp.has_focus() and not mods.editor.visible, "Escape returns to the selected Mod")
	_click(mods.get_node("Body/Scope/Common"))
	await process_frame
	_check(not ramp.is_visible_in_tree() and ramp.button_pressed, "switching tabs preserves the combination")
	_click(mods.get_node("Body/Reset"))
	_click(mods.get_node("Body/Scope/All"))
	await process_frame

func _check_board(mods: Control) -> void:
	var hidden: BaseButton = mods._buttons["hidden"]
	var slower: BaseButton = mods._buttons["half-time"]
	_click(hidden)
	mods.search.grab_focus()
	_press(KEY_D, 100)
	_press(KEY_T, 116)
	await process_frame
	_check(mods.search.first == "DT" and hidden.disabled and not hidden.is_visible_in_tree() and
		not mods.board.get_child(3).visible and mods._buttons["double-time"].is_visible_in_tree(),
		"search hides unmatched rows and columns")
	var match_code := mods._buttons["double-time"].get_node("Code") as Label
	_check(match_code.visible and not hidden.get_node("Code").visible,
		"only search matches show their abbreviation on the board")
	_check(mods.visible and mods.summary().codes == "HD", "search preserves an enabled non-match")
	_click(mods.get_node("Body/Footer/Tags").get_child(0))
	_check(not mods.search.active() and not match_code.visible and not slower.disabled and hidden.button_pressed,
		"the active strip brings a filtered Mod back")
	hidden.grab_focus()
	_press(KEY_PAGEDOWN)
	_check(root.gui_get_focus_owner() == mods._buttons["daycore"], "group navigation wraps in the same row")
	_press(KEY_PAGEUP)
	_check(hidden.has_focus(), "previous group wraps back")
	_press(KEY_RIGHT)
	_check(root.gui_get_focus_owner() == mods._buttons["daycore"], "arrow keys follow the visible columns")
	_click(mods.get_node("Body/Reset"))
	_click(mods.get_node("Body/Tempo"))
	await process_frame
	await process_frame
	var rate: Control = mods.rate
	_check(rate.is_visible_in_tree(), "footer opens the speed editor")
	_click(rate.get_node("Presets").get_child(2))
	_check(rate.slider.value == 1.5 and mods._buttons["double-time"].button_pressed,
		"rate preset lights up the corresponding key")
	_check(slower.replaces == "DT" and not slower.disabled, "a conflict is indicated without disabling the row")
	_check(rate.source_bpm > 0.0 and rate.get_node("Tempo/Source").is_visible_in_tree() and
		is_equal_approx(rate.get_node("Tempo/Target").text.to_float(), rate.source_bpm * 1.5),
		"rate preset displays the selected chart's effective BPM")
	_click(rate.get_node("Presets").get_child(1))
	_check(mods.summary().keys.is_empty() and not rate.get_node("Tempo/Source").visible,
		"neutral preset restores the original rate without a second BPM label")
	_press(KEY_ESCAPE)
	_check(mods.visible and not mods.editor.visible, "Escape dismisses customisation before the picker")
	_click(mods._buttons["double-time"])
	slower.grab_focus()
	_check(mods.get_node("Body/Hint/Replace/Names").text == "DT", "focused row names the replaced Mod")
	_click(slower)
	_check(mods.summary().codes == "HT", "the conflict preview matches the actual replacement")
	_click(mods.get_node("Body/Reset"))
	mods.model.SetTargetBpm(250.0, 249.0)
	mods._refresh()
	var readout := mods.get_node("Body/Tempo/Readout")
	_check(readout.get_node("Value").text == "0.996×" and rate.get_node("Entry").text == "0.996",
		"the speed readout keeps the precision of a target BPM close to normal speed")
	_click(mods.get_node("Body/Reset"))

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	var page := fixture.get_node("Select")
	var mods := fixture.get_node("Mods")
	var bars := page.get_node("Surface/Bars")
	var board := mods.get_node("Body/Board")
	page.chosen.connect(func(index: int, _details: Dictionary) -> void: chosen = index)
	page.configure({"gain": 0.0, "muted": true, "motion": false})
	await process_frame
	await process_frame
	for keys in [4, 7]:
		await _choose_keys(page, keys)
		var chart: int = page._chart.index
		_check(page._chart.keys == keys and page.navigation.mode == keys, "%dK filter" % keys)
		var picker := fixture.get_node("SkinPicker")
		_click(bars.get_node("Header/Skins"))
		await process_frame
		_check(picker.visible and not page.can_process() and picker.get_node("%Mode").text == "%dK" % keys,
			"header opens chart skins for the selected difficulty")
		_press(KEY_ESCAPE)
		_check(not picker.visible and page.can_process() and page._chart.index == chart and chosen == -1,
			"closing the header picker restores song selection")
		_click(bars.get_node("Footer/Skins"))
		await process_frame
		_check(picker.visible and not page.can_process() and picker.get_node("%Mode").text == "%dK" % keys,
			"open chart skins for the selected difficulty")
		_check(picker.display.values().top == 0, "covers stay independent")
		_click(picker.display.get_node("Top"))
		if keys == 4:
			_click(picker.get_node("%Apply"))
		else:
			_press(KEY_ESCAPE)
		_check(not picker.visible and page.can_process() and page._chart.index == chart and chosen == -1,
			"closing chart skins keeps the selected difficulty without starting")
		for row in page._count:
			for level in fixture.Row(row).count:
				_check(fixture.Level(row, level).keys == keys, "%dK filtered levels" % keys)
		_click(bars.get_node("Footer/Mods"))
		_check(mods.visible and not page.can_process(), "open Mods")
		_check(mods.rate.source_bpm == page._chart.bpm, "BPM follows the current difficulty")
		await process_frame
		_check(board.get_child_count() == 4, "all four Mod groups share the board")
		_check_common(mods)
		_click(mods.get_node("Body/Scope/All"))
		await process_frame
		var seen := {}
		for group in board.get_children():
			var cells := group.get_node("Keys")
			_check(cells.get_child_count() == 8, "eight keys per group")
			for tile in cells.get_children():
				var code: String = tile.get_node("Code").text
				var icon := tile.get_node("Art") as TextureRect
				_check(icon.texture != null and not tile.get_node("Code").visible and icon.modulate in [tile.IDLE, Color.WHITE],
					"%s has a neutral symbol before selection" % code)
				_check(tile.is_visible_in_tree() and not tile.disabled and board.get_global_rect().encloses(tile.get_global_rect()),
					"%s reachable without scrolling or switching groups" % code)
				for id in ["mods." + code, "mods.desc." + code, "mods.brief." + code]:
					_check(not tile.tr(id).is_empty() and tile.tr(id) != id, "missing translation " + id)
				_click(tile)
				_check(tile.button_pressed and mods.summary().codes == code, "%dK enable %s" % [keys, code])
				_check(icon.modulate.s > tile.IDLE.s and
					mods.get_node("Body/Footer/Tags").get_child(0).stamp == icon.texture,
					"%s selection lights up and reuses the same symbol in the footer" % code)
				seen[code] = true
				if code == "DA":
					_check(mods.editor.visible and mods.editor.sections.has("difficulty-adjust"),
						"difficulty adjustment opens automatically")
					_press(KEY_ESCAPE)
				_click(tile)
				_check(not tile.button_pressed and mods.summary().keys.is_empty(), "%dK disable %s" % [keys, code])
				_check(icon.modulate in [tile.IDLE, Color.WHITE], "%s returns to neutral" % code)
		_check(seen.size() == 32, "%dK all 32 tiles reachable" % keys)
		_click(mods._buttons["hidden"])
		_click(mods.get_node("Body/Done"))
		_check(page.can_process() and page._chart.index == chart and bars.get_node("Footer/Codes").text == "HD",
			"keep selection and apply Mods")
		_check(chosen == -1, "no accidental start")
		_click(bars.get_node("Footer/Start"))
		_check(chosen == chart, "%dK start sends the selected chart" % keys)
		chosen = -1
		_click(bars.get_node("Footer/Mods"))
		_click(mods.get_node("Body/Reset"))
		_click(mods.get_node("Body/Done"))
	await _choose_keys(page, 0)
	_check(page._count == 9 and page.navigation.mode == 0 and page._chart.keys == 7, "all keys keeps current difficulty")
	_click(bars.get_node("Footer/Mods"))
	await _check_expansion(mods)
	await _check_board(mods)
	_click(mods._buttons["flashlight"])
	_click(mods.get_node("Body/Customize"))
	await process_frame
	var size_entry: LineEdit = mods.editor.sections["flashlight"].get_node("Options")._fields["size"]
	size_entry.grab_focus()
	mods.shortcuts.values.mods = [KEY_1]
	_press(KEY_1, 49)
	_check(mods.visible and size_entry.has_focus(), "a printable binding leaves text input active")
	mods.shortcuts.values.mods = [KEY_F1]
	size_entry.text = "1.13"
	_press(KEY_F1)
	_check(not mods.visible and page.can_process(), "F1 commits the focused field and closes Mods")
	_check(is_equal_approx(mods.model.Options("flashlight")[0].value, 1.15), "FL input matches the slider step")
	print("4K / 7K and 32 Mods UI checks: %d errors" % errors)
	quit(errors)
