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
	key.physical_keycode = code
	key.unicode = character
	key.pressed = true
	root.push_input(key, true)
	key.pressed = false
	root.push_input(key, true)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	var page := fixture.get_node("Select")
	var mods := fixture.get_node("Mods")
	var bars := page.get_node("Surface/Bars")
	var tabs := mods.get_node("Body/Tabs")
	page.chosen.connect(func(index: int, _details: Dictionary) -> void: chosen = index)
	page.configure({"gain": 0.0, "muted": true, "motion": false})
	mods._motion = false
	await process_frame
	await process_frame
	for keys in [4, 7]:
		_click(bars.get_node("Search/Four" if keys == 4 else "Search/Seven"))
		var chart: int = page._chart.index
		_check(page._chart.keys == keys and page.navigation.mode == keys, "%dK filter" % keys)
		for row in page._count:
			for level in fixture.Row(row).count:
				_check(fixture.Level(row, level).keys == keys, "%dK filtered levels" % keys)
		_click(bars.get_node("Footer/Mods"))
		_check(mods.visible and not page.can_process(), "open Mods")
		var seen := {}
		for tab in tabs.get_children():
			_click(tab)
			await process_frame
			for tile in mods.get_node("Body/Grid").get_children():
				if not tile.is_visible_in_tree():
					continue
				var code: String = tile.get_node("Code").text
				for id in ["mods." + code, "mods.desc." + code]:
					_check(not tile.tr(id).is_empty() and tile.tr(id) != id, "missing translation " + id)
				_click(tile)
				_check(tile.button_pressed and mods.summary().codes == code, "%dK enable %s" % [keys, code])
				seen[code] = true
				_click(tile)
				_check(not tile.button_pressed and mods.summary().keys.is_empty(), "%dK disable %s" % [keys, code])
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
	_click(bars.get_node("Search/Any"))
	_check(page._count == 9 and page.navigation.mode == 0 and page._chart.keys == 7, "all keys keeps current difficulty")
	_click(bars.get_node("Footer/Mods"))
	_click(mods._buttons["flashlight"])
	var size_entry: LineEdit = mods.detail.get_node("Options")._fields["size"]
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
