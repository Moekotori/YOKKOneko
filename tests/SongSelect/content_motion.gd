extends SceneTree
## Small local fixtures for content refreshes and interruptions. No catalog or audio session.
const Motion := preload("res://components/motion/preference.gd")
var _errors := 0

class Transport extends Node:
	var ShowPresses := true
	var ReplayMinSpeed := 0.1
	var ReplayMaxSpeed := 2.0
	var ReplaySpeed := 1.0
	var ReplayRate := 1.0
	var ReplayPaused := false
	var ReplayPositionMs := 0.0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		_errors += 1
		push_error(label)

func _frames(count: int) -> void:
	for i in count:
		await process_frame

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	await _sheet()
	await _replays()
	await _replay_controls()
	await _mods()
	await _downloads()
	await process_frame
	print("Content motion checks: ", _errors, " errors")
	quit(int(_errors != 0))

func _sheet() -> void:
	var sheet := preload("res://components/studio_sheet.tscn").instantiate()
	root.add_child(sheet)
	sheet.present("stats.title", "", Vector2(900, 650), true)
	await _frames(17)
	var column: Control = sheet.get_node("Panel/Column")
	sheet.present("skills.open", "", Vector2(1020, 720), false)
	await _frames(3)
	var alpha := column.modulate.a
	_check(alpha > 0.28 and alpha < 1 and sheet.modulate.a == 1, "Only the subpage blends")
	sheet.present("skills.open", "", Vector2(1020, 720), false)
	_check(column.modulate.a == alpha, "A refresh keeps the current pose")
	sheet.close()
	_check(not sheet.visible and column.modulate.a == 1, "Immediate close during a subpage change")
	sheet.present("stats.title", "", Vector2(900, 650), false)
	sheet.present("skills.open", "", Vector2(1020, 720), false)
	_check(column.modulate.a == 1 and sheet.modulate.a == 1, "Subpages inherit the disabled opening preference")
	sheet.close()
	sheet.present("stats.title", "", Vector2(900, 650), true)
	await _frames(2)
	Motion.apply(root, false)
	_check(sheet.modulate.a == 1 and sheet.get_node("Panel").scale == Vector2.ONE,
		"The viewport can stop an open sheet mid-entrance")
	sheet.free()
	Motion.apply(root, true)

func _replays() -> void:
	var demo: Node = load("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(demo)
	var page := demo.get_node("Select")
	var scores := page.get_node("Surface/Details/Scores")
	var local: Dictionary = scores._rows[0].duplicate()
	local.replay = "mine"
	var guest := {"file": "take.mr", "name": "Malody 01.mr", "game": "Malody", "player": "Rin",
		"local": false, "score": 994512, "combo": 480, "played": 1, "mods": "DT", "best": false, "rival": false}
	var merged := [guest, local]
	scores.read_rankings = func(_chart: int, recent: bool, _first: int, _count: int) -> Dictionary:
		return {"total": merged.size(), "rows": [local, guest] if recent else merged}
	scores.refresh_rankings()
	await _frames(3)
	var first: Control = scores._views[0]
	_check(first._recording and first.display_name() == "Rin" and first.over_play(Vector2(610, 34)),
		"Imported recording plays from the right edge of the existing card")
	_check(not first.get_node("Grade").visible, "Recordings leave the grade column to playback")
	var running: Tween = scores._shift
	scores.refresh_rankings()
	_check(scores._shift == running, "Background refresh preserves row motion")
	scores.set_player_name("Neko")
	_check(first.display_name() == "Rin" and scores._views[1].display_name() == "Neko",
		"Local rename keeps the guest identity")
	scores.sort_scores(true)
	await _frames(2)
	_check(first.playback_path() == "@local:mine" and first.display_name() == "Neko" and
		first.over_play(Vector2(136, 47)), "A reused row restores the local name and play target")
	_check(first.get_node("Grade").visible and first.get_node("Grade").text == local.grade,
		"A reused row restores the local grade")
	_check(scores._views[1].position.y < scores.STEP, "Replay and local score move together when sorted")
	scores.sort_scores(false)
	await _frames(24)
	_check(first.position == Vector2.ZERO and scores._views[1].position.y == scores.STEP, "Reversal settles on the correct rows")
	page.bars.query.grab_focus()
	await _frames(2)
	page.bars.query.release_focus()
	scores.sort_scores(true)
	await _frames(3)
	page._set_motion(false, false)
	_check(first.position == Vector2.ZERO and scores._views[1].position.y == scores.STEP and
		not scores._shift.is_running(), "Disabling motion settles a live reorder")
	_check(page.bars.query.get_parent()._focus_in.amount == 1.0, "Search focus reaches rest on motion off")
	var requests := []
	page.chosen.connect(func(_index: int, details: Dictionary) -> void: requests.append(details))
	for down in [true, false]:
		var mouse := InputEventMouseButton.new()
		mouse.position = Vector2(136, 47)
		mouse.button_index = MOUSE_BUTTON_LEFT
		mouse.pressed = down
		scores._gui_input(mouse)
	_check(requests == [{"replay_path": "@local:mine"}] and not page.get_node("Tools").visible,
		"Local play icon directly requests the linked recording, without opening score details")
	for down in [true, false]:
		var mouse := InputEventMouseButton.new()
		mouse.position = Vector2(610, scores.STEP + 34)
		mouse.button_index = MOUSE_BUTTON_LEFT
		mouse.pressed = down
		scores._gui_input(mouse)
	_check(requests.back() == {"replay_path": "take.mr"} and not page.get_node("ScoreReport").visible,
		"Imported recording still plays directly from the right arrow")
	demo.free()
	Motion.apply(root, true)

func _replay_controls() -> void:
	var controls := preload("res://pages/play/replay_controls.tscn").instantiate()
	root.add_child(controls)
	var transport := Transport.new()
	var data := {"automatic": true, "cinema": false, "clip": false, "end": 60000}
	controls.begin()
	controls.present(transport, data)
	await _frames(2)
	var mini: Button = controls.get_node("%Mini")
	var panel: Control = controls.get_node("%Panel")
	_check(mini.visible and mini.modulate.a < 1, "Replay transport enters folded")
	controls._expand(true)
	await _frames(3)
	var alpha := panel.modulate.a
	transport.ReplayPositionMs = 12000.0
	controls.present(transport, data)
	_check(alpha < 1 and panel.modulate.a == alpha and controls.get_node("%Seek").value == 12000,
		"Position updates remain immediate during expansion and preserve the running tween")
	controls._expand(false)
	controls.dismiss()
	_check(panel.modulate.a == 1 and mini.modulate.a == 1 and not controls.visible, "Dismiss settles both views")
	controls.present(transport, data, Rect2(), false)
	controls._expand(true)
	_check(panel.modulate.a == 1, "Motion off reaches the full replay controls immediately")
	controls.free()
	transport.free()

func _mods() -> void:
	var mods := preload("res://pages/play/mods/mods.tscn").instantiate()
	mods.preview = true
	root.add_child(mods)
	mods.open("Waterfall", null, true, 108.0)
	await _frames(20)
	mods.search.text = "DT"
	mods.search.refresh_matches()
	mods._toggle("double-time")
	await _frames(3)
	var tags := mods.get_node("Body/Footer/Tags")
	var tag: BaseButton = tags.get_child(0)
	_check(tag.modulate.a < 1 and mods.board.modulate.a < 1, "Search results and new tag reveal")
	tag.grab_focus()
	mods._refresh()
	_check(tags.get_child(0) == tag and tag.has_focus(), "Refresh retains the active Mod and focus")
	Motion.apply(root, false)
	_check(tag.modulate.a == 1 and mods.board.modulate.a == 1, "Motion off settles nested controls")
	mods._reset()
	_check(tags.get_child_count() == 0, "Reset removes tags immediately")
	mods.free()
	Motion.apply(root, true)

func _downloads() -> void:
	var downloads := preload("res://pages/downloads/downloads.tscn").instantiate()
	downloads.hide()
	root.add_child(downloads)
	downloads.open(true)
	await _frames(3)
	var list := downloads.get_node("%Catalog").get_node("%List")
	var rows: GridContainer = list.get_node("%Rows")
	_check(rows.get_child_count() > rows.columns * 6, "Offline catalog supplies multiple screens")
	var first: Control = rows.get_child(0)
	var second: Control = rows.get_child(rows.columns)
	_check(first.modulate.a > second.modulate.a and second.modulate.a < 1,
		"The first row leads the second row")
	_check(rows.get_child(-1).modulate.a == 1, "Off-screen cards have no entry tween")
	list.set_compact(true)
	_check(rows.modulate.a < 1, "Density change keeps the grid interactive")
	downloads.hide()
	_check(first.modulate.a == 1 and second.modulate.a == 1 and rows.modulate.a == 1,
		"Hiding cancels the entire visible cascade")
	downloads.free()
