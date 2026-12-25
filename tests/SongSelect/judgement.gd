extends SceneTree
## Exercise the selection and settings entry points without a library, audio or live preference writes.
const PanelScene := preload("res://pages/play/judgement/judgement.tscn")
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(value: bool, label: String) -> void:
	if not value:
		push_error(label)
		errors += 1

func _press(code: Key) -> void:
	var e := InputEventKey.new()
	e.keycode = code
	e.physical_keycode = code
	e.pressed = true
	root.push_input(e, true)
	e.pressed = false
	root.push_input(e, true)

func _click(button: Control) -> void:
	var e := InputEventMouseButton.new()
	e.button_index = MOUSE_BUTTON_LEFT
	e.position = button.get_global_rect().get_center()
	e.pressed = true
	root.push_input(e, true)
	e.pressed = false
	root.push_input(e, true)

func _type(edit: LineEdit, value: String) -> void:
	edit.grab_focus()
	edit.text = value
	_press(KEY_ENTER)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	await process_frame
	var page := fixture.get_node("Select")
	var panel := fixture.get_node("Judgement")
	var table := panel.get_node("Body/Rows")
	var tabs := panel.get_node("Body/Tabs")
	var button := page.get_node("Surface/Bars/Footer/Judgement")
	page.configure({"gain":0.0, "muted":true, "motion":false})
	_check(not panel.visible and button.caption == "Neko 90%", "OD9 is matched before opening F6")
	_press(KEY_F6)
	await process_frame
	await process_frame
	_check(panel.visible and panel.preview and not page.can_process() and panel._data.style == "Neko", "F6 isolates selection")
	_check(panel._data.automatic and panel.get_node("Body/Follow").button_pressed and panel._data.width_percent == 90
		and panel.get_node("Body/ResetAll").disabled and panel.model.Probe(36.01) == "GREAT", "default Neko follows OD9")
	_press(KEY_PAGEDOWN)
	_check(panel._data.style == "Bms7" and page._chart.index == 31, "PgDown changes rule only")
	await process_frame
	_check(panel._data.automatic and panel._data.source_od == 9 and panel._data.level == 1 and
		not panel.get_node("Body/Link").button_pressed and panel.model.Probe(130) == "BAD", "OD9 to BMS R1")
	_click(panel.get_node("Body/Variants").get_child(1))
	_check(panel._data.style == "Bms5" and panel.get_node("Body/Link").button_pressed, "5KEY variant")
	_click(panel.get_node("Body/Levels").get_child(1))
	var early := table.get_child(0).get_node("Early/Entry") as LineEdit
	_type(early, "8,75")
	_check(panel._data.rows[0].late == 8.75 and panel.visible, "linked decimal edit")
	_click(panel.get_node("Body/Link"))
	_click(table.get_child(0).get_node("Late/More"))
	_check(panel._data.rows[0].late == 9.75 and panel._data.rows[0].early == 8.75, "independent late edit")
	_type(early, "500")
	_check(panel._invalid and panel._data.rows[0].early == 8.75, "crossed window rejected")
	_click(panel.get_node("Body/Reset"))
	_check(not panel._invalid and not panel._data.edited and panel._data.level == 1, "reset one difficulty")
	_click(tabs.get_child(2))
	_check(panel._data.level == -1 and not table.get_child(4).get_node("Late/Entry").editable, "stable early only")
	await process_frame
	_click(panel.get_node("Body/Variants").get_child(1))
	_type(panel.get_node("Body/Od/Entry"), "8.5")
	_type(panel.get_node("Body/Release/Entry"), "120%")
	_check(panel._data.level == 85 and panel._data.release == 120 and panel._data.style == "OsuLazer", "lazer level and release")
	_click(panel.get_node("Body/Follow"))
	_check(panel._data.level == -1 and panel._data.release == 100, "return to chart OD")
	_type(early, "12.25")
	_check(panel._data.level == 90 and panel._data.rows[0].early == 12.25, "manual windows pin OD")
	_click(tabs.get_child(3))
	await process_frame
	_click(panel.get_node("Body/Variants").get_child(2))
	_click(panel.get_node("Body/Levels").get_child(4))
	_check(panel._data.style == "MalodyPro" and panel.model.Probe(20.1) == "COOL", "Malody V Pro E")
	_click(tabs.get_child(4))
	await process_frame
	_check(panel._data.automatic and panel._data.level == 5, "OD9 to J5")
	_click(panel.get_node("Body/Apply"))
	_press(KEY_LEFT)
	_check(button.caption == "Etterna J4", "footer follows new difficulty")
	_press(KEY_RIGHT)
	_check(button.caption == "Etterna J5", "converting back does not drift")
	_press(KEY_F6)
	await process_frame
	_click(panel.get_node("Body/Levels").get_child(5))
	_check(panel._data.level == 9 and panel._data.grace == 250, "Etterna Justice")
	_click(panel.get_node("Body/Apply"))
	_check(page.can_process() and not panel.visible and button.caption == "Etterna Justice", "apply and resume")
	_click(button)
	_press(KEY_PAGEUP)
	_click(panel.get_node("Body/ResetAll"))
	_check(panel._data.style == "Neko" and panel._data.automatic and panel._data.width_percent == 90
		and not panel._data.can_reset, "reset all restores matching on the current chart")
	_press(KEY_ESCAPE)
	_check(not panel.visible and page.can_process() and panel.caption() == "Etterna Justice", "cancel rolls back")
	fixture.queue_free()
	await process_frame
	await _persistence()
	_legacy_bindings()
	var play := preload("res://pages/play/play.tscn").instantiate()
	play.get_node("Judgement").preview = true
	play.get_node("Mods").preview = true
	root.add_child(play)
	_check(play.get_node("Round").get("RuleSelector") == play.get_node("Judgement/Model"), "production round selection")
	play.queue_free()
	await process_frame
	# Let the language autoload enter the tree before compiling the drawer.
	var drawer := (load("res://pages/settings/drawer.tscn") as PackedScene).instantiate()
	root.add_child(drawer)
	drawer.get_node("%EditJudgement").pressed.emit()
	_check(drawer.editing_keys and drawer._editor.visible and not drawer.get_node("Drawer").visible, "settings entry")
	_press(KEY_ESCAPE)
	_check(not drawer.editing_keys and drawer.get_node("Drawer").visible, "settings restore")
	drawer.queue_free()
	await process_frame
	print("Judgement UI: %d errors" % errors)
	quit(1 if errors else 0)

func _legacy_bindings() -> void:
	var file := FileAccess.create_temp(FileAccess.READ_WRITE, "neko-judge-keys", "cfg", true)
	var path := file.get_path_absolute()
	file.close()
	var prefs := ConfigFile.new()
	prefs.set_value("bindings", "random", [KEY_F6])
	prefs.save(path)
	var profile := preload("res://app/shortcuts.gd").new()
	profile.restore(path)
	_check(profile.values.random == [KEY_F6] and profile.values.judgement == [KEY_F7],
		"preserve pre-existing F6 binding in older preferences")
	DirAccess.remove_absolute(path)

func _persistence() -> void:
	var file := FileAccess.create_temp(FileAccess.READ_WRITE, "neko-judgement", "cfg", true)
	var path := file.get_path_absolute()
	file.close()
	var panel := PanelScene.instantiate()
	panel.hide()
	panel.preferences_path = path
	root.add_child(panel)
	panel.open({"od": 7.3}, false)
	panel._family("Osu")
	panel._edit(13.25, 0, false)
	panel._release(125)
	panel._apply()
	panel.queue_free()
	await process_frame
	var fresh := PanelScene.instantiate()
	fresh.hide()
	fresh.preferences_path = path
	root.add_child(fresh)
	fresh.open({"od": 5.0}, false)
	_check(fresh._data.level == 73 and fresh._data.release == 125 and fresh._data.rows[0].early == 13.25,
		"saved rule survives new scene and different chart")
	fresh._reset_all()
	fresh._apply()
	var restored := PanelScene.instantiate()
	restored.hide()
	restored.preferences_path = path
	root.add_child(restored)
	restored.open({"od": 9.0}, false)
	_check(restored.caption() == "Neko 90%" and restored._data.automatic and not restored._data.can_reset, "reset all persisted")
	restored._family("Osu")
	_check(restored._data.level == -1 and restored._data.release == 100 and not restored._data.edited, "automatic defaults after reset")
	restored.for_chart({"bms_rank": 1, "source_keys": 7}, null)
	_check(restored._data.level >= 0 and restored._data.automatic, "BMS to OD")
	restored._family("Bms")
	_check(restored._data.level == 1, "native BMS rank")
	restored._cancel()
	restored.queue_free()
	fresh.queue_free()
	DirAccess.remove_absolute(path)
