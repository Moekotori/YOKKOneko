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
	_check(not panel.visible and button.caption == "osu!lazer OD9", "OD9 is matched before opening F6")
	_press(KEY_F6)
	await process_frame
	await process_frame
	_check(panel.visible and panel.preview and not page.can_process() and panel._data.style == "OsuLazer", "F6 isolates selection")
	var tails := panel.get_node("Body/Tails") as CheckButton
	var mines := panel.get_node("Body/MineOptions/Mines") as CheckButton
	_check(panel._data.automatic and panel._data.source_od == 9 and tails.button_pressed
		and not mines.is_visible_in_tree(), "osu!mania hides the mine row")
	panel.for_chart({"bms_rank":-1, "source_keys":5}, null)
	_check(panel._data.auto_keys and panel._data.style == "Bms5", "unranked BMS starts on beatoraja AUTO")
	panel.for_chart({"bms_rank":1, "source_keys":7}, null)
	_check(panel._data.style == "Bms7" and panel._data.level == 1, "BMS follows source keys and RANK")
	panel.for_chart({"od":9.0}, null)
	_check(panel._data.style == "OsuLazer" and panel._data.od == 9, "ordinary chart keeps lazer OD9")
	var reset := panel.get_node("Body/Reset")
	var params := page.get_node("Surface/Details/Info/Stats/Parameters") as Label
	var od := panel.get_node("Body/Od/Slider") as HSlider
	var levels := panel.get_node("Body/Levels")
	_check(table.find_children("*", "LineEdit", true, false).is_empty() and reset.disabled and
		od.visible and od.value == 9, "OD control and read-only table")
	var tail_label: Label = panel.get_node("Body/TailLabel")
	_check(tail_label.text == "judge.tails", "Tail judgement toggle label")
	if TranslationServer.get_locale() == "zh_CN":
		_check(tail_label.tr(tail_label.text) == "尾判", "Chinese tail judgement label")
	od.value = 7.3
	_check(panel.caption() == "osu!lazer OD7.3" and not reset.disabled and panel.model.Probe(16) == "MAX",
		"OD changes the preset and preview")
	var ruler := panel.get_node("Body/Ruler") as Control
	var pointer := InputEventMouseMotion.new()
	pointer.position = ruler.get_global_rect().get_center() + Vector2(132, 0)
	root.push_input(pointer, true)
	_check(ruler.get_node("Readout").text.ends_with("200") and table.get_child(2)._highlight
		and not table.get_child(0)._highlight, "ruler and table show the same nonzero hit")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://osu-od.png")
	_click(panel.get_node("Body/Apply"))
	await process_frame
	_check(params.text == "OD 9 → 7.3   HP 6" and page.popups.get_node("Scroll/Od/Slider").value == 7.3,
		"OD on chart strip and speed panel")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://od-stats.png")
	_press(KEY_F6)
	await process_frame
	_click(reset)
	_check(panel._data.automatic and od.value == 9, "reset to OD9")
	_press(KEY_ESCAPE)
	_check(params.text.contains("7.3") and panel.model.Probe(16) == "MAX", "cancel reset keeps OD7.3")
	_press(KEY_F6)
	await process_frame
	_click(reset)
	_click(panel.get_node("Body/Apply"))
	_check(params.text == "OD 9   HP 6", "restore original chart strip")
	_press(KEY_F6)
	await process_frame
	_click(tabs.get_child(4))
	await process_frame
	var no_pause := panel.get_node("Body/PauseOptions/NoPause") as CheckButton
	_check(no_pause.is_visible_in_tree() and no_pause.button_pressed and mines.is_visible_in_tree(),
		"Etterna offers mines and defaults to No Pause")
	_check(levels.visible and levels.get_child_count() == 6 and levels.get_child(1).active, "Etterna follows J5")
	_click(levels.get_child(3))
	_check(panel.caption() == "Etterna J7" and table.get_child(0).get_node("Early").text == "11.25", "choose J7")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://etterna-j.png")
	_click(panel.get_node("Body/Apply"))
	_check(params.text.contains("Etterna J7"), "show J7 even on an osu!mania chart")
	_press(KEY_F6)
	await process_frame
	_click(reset)
	_check(panel.caption() == "Etterna J5", "restore Etterna automatic level")
	_click(mines)
	_check(not panel._data.mines_enabled and not mines.button_pressed, "disable mines on an ordinary chart")
	_click(mines)
	_check(panel._data.mines_enabled and mines.button_pressed, "enable mines on an ordinary chart")
	_click(tabs.get_child(5))
	await process_frame
	_check(panel.caption() == "StepMania J5" and levels.get_child_count() == 9 and mines.is_visible_in_tree()
		and no_pause.is_visible_in_tree() and no_pause.button_pressed, "StepMania defaults to No Pause")
	_click(levels.get_child(8))
	_check(panel.caption() == "StepMania J9" and panel.model.Probe(36.01) == "MISS", "StepMania scales W5")
	for family: String in panel.TABS:
		panel._family(family)
		_check(mines.is_visible_in_tree() == (family in ["Bms", "Quaver", "Etterna", "StepMania"])
			and no_pause.is_visible_in_tree() and no_pause.button_pressed == (family in ["Etterna", "StepMania"]),
			"options for " + family)
	_click(tabs.get_child(7))
	await process_frame
	_check(panel.caption() == "EZ2AC FNEX" and panel._data.od == -1 and not tails.visible
		and not panel._data.judge_tails and not panel.model.SetOd(80), "FNEX has no OD or tail switch")
	_check(panel.model.Probe(16.67) == "KOOL" and panel.model.Probe(16.68) == "COOL"
		and panel.model.Probe(40) == "GOOD" and panel.model.Probe(90) == "MISS"
		and panel.model.Probe(101) == "FAIL" and panel.model.Probe(-117) == "—"
		and table.get_child(3).get_node("Name").text == "MISS" and not table.get_child(4).visible,
		"FNEX has five grades, including distinct MISS and FAIL")
	if DisplayServer.get_name() != "headless":
		var initial := TranslationServer.get_locale()
		for language in ["zh_CN", "en", "ja", "ko"]:
			TranslationServer.set_locale(language)
			await process_frame
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("user://ez2ac-" + language + ".png")
		TranslationServer.set_locale(initial)
	_click(tabs.get_child(8))
	await process_frame
	_check(panel.caption() == "O2Jam Normal" and panel._data.od == -1 and not panel.model.SetOd(70)
		and panel._data.pills and not panel._data.fixed_timing and tails.visible
		and panel._data.rows.size() == 3 and panel._data.rows[2].grade == "BAD"
		and panel.model.Probe(0) == "COOL", "O2Jam uses BPM with no OD override")
	_click(panel.get_node("Body/Variants").get_child(2))
	_check(panel.caption() == "O2Jam Hard", "O2Jam gauge")
	_click(tabs.get_child(2))
	_check(tails.visible and tails.button_pressed, "switching away restores the tail preference")
	_press(KEY_PAGEUP)
	_check(panel._data.style == "Bms7" and page._chart.index == 31, "PgUp changes game only")
	await process_frame
	_check(panel._data.automatic and panel._data.source_od == 9 and panel._data.level == 1 and
		table.get_child(3).get_node("Late").text == "140" and panel.model.Probe(130) == "BAD", "OD9 to BMS R1")
	_click(panel.get_node("Body/Variants").get_child(1))
	_check(panel._data.style == "Bms5", "5KEY variant")
	_click(panel.get_node("Body/Variants").get_child(2))
	panel.for_chart({"bms_rank":3, "bms_percent":90, "source_keys":5}, null)
	_check(panel._data.auto_keys and panel._data.style == "Bms5" and panel.model.Probe(45) == "GREAT"
		and panel.model.Probe(45.01) == "GOOD", "beatoraja AUTO follows native keys and extended rank")
	panel.for_chart({"od":9.0}, null)
	_click(tabs.get_child(2))
	await process_frame
	_click(panel.get_node("Body/Variants").get_child(0))
	_check(panel._data.level == -1 and table.get_child(4).get_node("Late").text == "—", "stable early only")
	_click(panel.get_node("Body/Variants").get_child(1))
	_check(panel.caption() == "osu!ScoreV2 OD9" and panel.model.Probe(15) == "MAX"
		and panel.model.Probe(-110) == "50" and panel.model.Probe(110) == "MISS"
		and panel._data.tail_late == 150.75 and table.get_child(4).get_node("Late").text == "—",
		"ScoreV2 follows chart OD with early-only 50 and wider releases")
	_click(panel.get_node("Body/Variants").get_child(2))
	_check(panel._data.style == "OsuLazer" and panel.model.Probe(110) == "50", "lazer also accepts late 50")
	_click(tails)
	_check(not panel._data.judge_tails and not panel._data.timed and panel._data.level == -1,
		"tail switch does not pin OD")
	_click(tabs.get_child(3))
	await process_frame
	_click(panel.get_node("Body/Variants").get_child(2))
	_check(panel._data.style == "MalodyPro" and not tails.button_pressed and panel._data.level == 2, "Malody V Pro C")
	_click(tabs.get_child(4))
	await process_frame
	_check(panel._data.automatic and panel._data.level == 5, "OD9 to J5")
	_click(panel.get_node("Body/Apply"))
	_press(KEY_UP)
	_check(button.caption == "Etterna J4", "footer follows new difficulty")
	_press(KEY_DOWN)
	_check(button.caption == "Etterna J5", "converting back does not drift")
	_click(button)
	await process_frame
	_press(KEY_PAGEUP)
	_click(tails)
	_check(panel._data.style == "MalodyPro" and tails.button_pressed, "variant and toggle survive apply")
	_press(KEY_ESCAPE)
	_check(not panel.visible and page.can_process() and panel.caption() == "Etterna J5"
		and not panel.model.Summary().judge_tails, "cancel rolls back game and switch")
	_press(KEY_F6)
	await process_frame
	_click(tabs.get_child(7))
	_click(panel.get_node("Body/Apply"))
	_press(KEY_UP)
	_check(button.caption == "EZ2AC FNEX" and not page.popups.get_node("Scroll/Od/Slider").editable,
		"changing charts preserves fixed timing in the footer and disables the OD shortcut")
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
	drawer._editor._family("Osu")
	_check(not drawer._editor.get_node("Body/MineOptions").visible, "global settings respect the current game")
	_press(KEY_ESCAPE)
	_check(not drawer.editing_keys and drawer.get_node("Drawer").visible, "settings restore")
	var live := PanelScene.instantiate()
	live.preview = true
	live.hide()
	root.add_child(live)
	live.for_chart({"has_mines": false}, null)
	live.model.SelectFamily("Quaver")
	drawer.judgement_model = live.model
	drawer.get_node("%EditJudgement").pressed.emit()
	var shared := drawer._editor.get_node("Body/MineOptions/Mines") as CheckButton
	_check(shared.is_visible_in_tree() and shared.button_pressed, "shared settings allow toggling without mines")
	_click(shared)
	live.for_chart({"has_mines": true}, null)
	_check(not shared.disabled and not shared.button_pressed, "late chart analysis preserves the toggle")
	_press(KEY_ESCAPE)
	_check(live.model.Summary().mines_enabled, "cancel restores the shared preference")
	live.queue_free()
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
	panel.open({"od": 7.3, "has_mines": false}, false)
	await process_frame
	panel._family("Etterna")
	_click(panel.get_node("Body/PauseOptions/NoPause"))
	_check(panel.get_node("Body/MineOptions/Mines").is_visible_in_tree() and panel.get_node("Body/MineOptions/Mines").button_pressed,
		"mines default on without a mine chart")
	_click(panel.get_node("Body/MineOptions/Mines"))
	panel._family("Osu")
	await process_frame
	_click(panel.get_node("Body/PauseOptions/NoPause"))
	_click(panel.get_node("Body/Tails"))
	_click(panel.get_node("Body/Variants").get_child(1))
	panel.get_node("Body/Od/Slider").value = 8.6
	_click(panel.get_node("Body/Apply"))
	panel.queue_free()
	await process_frame
	var restored := PanelScene.instantiate()
	restored.hide()
	restored.preferences_path = path
	root.add_child(restored)
	restored.open({"od": 5.0, "has_mines": false}, false)
	_check(restored.caption() == "osu!ScoreV2 OD8.6" and not restored._data.automatic and not restored._data.judge_tails
		and not restored._data.mines_enabled and not restored.get_node("Body/MineOptions").visible,
		"saved OD, game and switches survive reload and changing OD")
	_click(restored.get_node("Body/Reset"))
	_check(restored.caption() == "osu!ScoreV2 OD5" and restored.model.Probe(12) == "MAX", "reset follows new OD")
	restored.for_chart({"has_mines": true}, null)
	var pause := restored.get_node("Body/PauseOptions/NoPause") as CheckButton
	_check(pause.button_pressed, "osu!mania opt-in persists across versions")
	restored._family("StepMania")
	_check(pause.button_pressed, "StepMania unaffected by Etterna opt-out")
	restored._family("Etterna")
	_check(not pause.button_pressed, "Etterna No Pause opt-out persists")
	var mines := restored.get_node("Body/MineOptions/Mines") as CheckButton
	_check(not mines.disabled and not mines.button_pressed, "reselecting a mine chart restores preference")
	_click(mines)
	_check(restored._data.mines_enabled, "mines can be re-enabled")
	restored.for_chart({"bms_rank": 1, "source_keys": 7}, null)
	_check(restored._data.level >= 0 and restored._data.automatic, "BMS to OD")
	restored._family("Bms")
	_check(restored._data.level == 1, "native BMS rank")
	restored._cancel()
	restored.queue_free()
	DirAccess.remove_absolute(path)
