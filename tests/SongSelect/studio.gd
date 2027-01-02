extends SceneTree

var errors := 0
func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, context: String) -> void:
	if not ok:
		push_error(context)
		errors += 1

func _capture(name: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://" + name + ".png")

func _rests(practice: RefCounted, profile: Dictionary) -> void:
	var picker: Control = practice._editor.rests
	_check(not picker.visible, "No empty picker on a continuous chart")
	var ranges := [Vector2i(2001, 4000), Vector2i(6001, 8500), Vector2i(11001, 13000), Vector2i(16001, 20000)]
	var sparse := {"duration": 23.0, "rests_ms": ranges,
		"press": PackedFloat32Array([4, 7, 0, 0, 6, 5, 0, 0, 3, 7, 6, 0, 0, 5, 6, 4, 0, 0, 0, 0, 6, 4, 3]),
		"release": PackedFloat32Array(), "low": PackedFloat32Array(), "high": PackedFloat32Array()}
	sparse.release.resize(sparse.press.size())
	practice.load_progress(0, sparse)
	await process_frame
	await process_frame
	var times := picker.get_node("Times")
	_check(picker.visible and times.get_child_count() == 3, "Page long rest lists with three buttons")
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = times.get_child(1).get_global_rect().get_center()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		root.push_input(event, true)
	_check(practice._read_range() == Vector2i(7500, 11001) and times.get_child(1).button_pressed,
		"One click selects the next section with a one-second musical pickup")
	_check(not practice._save_button.disabled and practice._play_button.text == "studio.start",
		"The section is immediately ready to play or save")
	await _capture("practice-rests")
	practice._range(6.5, 7.0)
	_check(practice._save_button.disabled and practice._play_button.text == "practice.following",
		"A manually selected empty break cannot be saved or launched")
	practice._play_button.pressed.emit()
	_check(practice._read_range() == Vector2i(7500, 11001) and not practice._save_button.disabled,
		"Manual break recovery uses the same pickup")
	picker.get_node("Next").pressed.emit()
	times.get_child(0).pressed.emit()
	_check(practice._read_range() == Vector2i(19000, 22641), "Last page includes the final note")
	var graph: Control = practice._rail
	for down in [true, false]:
		var tap := InputEventScreenTouch.new()
		tap.position = Vector2(graph.size.x * 3 / graph.duration, graph.size.y * 0.5)
		tap.pressed = down
		graph._gui_input(tap)
	_check(practice._read_range() == Vector2i(3000, 6001) and times.get_child(0).button_pressed,
		"Tap the shaded band to select its following section and return to the first page")
	sparse.rests_ms = [Vector2i(3501, 4000), ranges[1]]
	practice.load_progress(0, sparse)
	times.get_child(0).pressed.emit()
	_check(practice._read_range() == Vector2i(3501, 6001),
		"A short authored break never reintroduces the preceding note")
	practice.load_progress(0, profile)
	_check(not picker.visible and not picker.inside_rest(), "Refreshing the profile removes stale intervals")

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560,1440)
	var page := preload("res://pages/play/play.tscn").instantiate()
	root.add_child(page)
	await process_frame
	var data := {"index": 0, "identity": "studio-test", "title": "Test", "version": "4K",
		"stable_ms": -8, "end_ms": 22640, "length": 23}
	var studio := page.get_node("Studio")
	var sheet := page.get_node("Sheet")
	page.fit_safe_area(Vector2(136,0), Vector2(0,28))
	_check(page.get_node("Select/Cover").size == page.size and page.get_node("Select/Surface").position.x == 136,
		"notch inset must not leave an empty strip beside cover art")
	_check(sheet.z_index > 1 and page.get_node("Select/Popovers").z_index > 1, "dialogs must cover the active card")
	page.fit_safe_area(Vector2.ZERO, Vector2.ZERO)
	var select := page.get_node("Select")
	var tools := select.get_node("Tools")
	select._chart = data
	select._group = {"liked": false}
	select._count = 1
	select._catalog = page.get_node("Catalog")
	select._motion = false
	var practice = select._practice
	var key := InputEventKey.new()
	key.pressed = true
	key.keycode = KEY_F5
	root.push_input(key, true)
	await process_frame
	_check(tools.visible and not sheet.visible and practice._stop.value > 22.6, "F5 opens practice directly")
	var chart_profile := {"duration": 22.641, "press": PackedFloat32Array([1, 5, 8, 4, 6, 2, 1, 3]),
		"release": PackedFloat32Array([0, 1, 5, 1, 0, 2, 0, 1]), "low": PackedFloat32Array([1, 1, 0, -2, 1, 1, 2, 1]),
		"high": PackedFloat32Array([1, 1, 1, 2, 1, 1, 2, 1])}
	practice.load_progress(1, chart_profile)
	_check(not practice._rail.visible, "outdated chart ignored")
	practice.load_progress(0, chart_profile)
	await process_frame
	await process_frame
	var graph: Control = practice._rail
	_check(graph.visible and graph.size.x > 300 and graph.readout(.4).contains("-2.00"), "density and signed SV")
	for pressed in [true, false]:
		var drag := InputEventScreenTouch.new()
		drag.index = 1
		drag.pressed = pressed
		drag.position = Vector2(graph.size.x * (.8 if pressed else .2), 32)
		graph._gui_input(drag)
	_check(absf(practice._start.value - 4.528) < .002 and absf(practice._stop.value - 18.113) < .002,
		"practice accepts backwards touch drags")
	var touch := InputEventScreenTouch.new()
	touch.pressed = true
	touch.position = graph.size * Vector2(0.2, 0.32)
	graph._gui_input(touch)
	var move := InputEventScreenDrag.new()
	move.position = graph.size * Vector2(0.35, 0.32)
	graph._gui_input(move)
	_check(practice._read_range() == Vector2i(4528, 18113), "Draft does not change either field before release")
	graph.notification(Node.NOTIFICATION_WM_WINDOW_FOCUS_OUT)
	touch.pressed = false
	touch.position = move.position
	graph._gui_input(touch)
	_check(practice._read_range() == Vector2i(4528, 18113), "Focus loss cancels the grip")
	touch.pressed = true
	touch.position = graph.size * Vector2(0.8, 0.68)
	graph._gui_input(touch)
	touch.pressed = false
	touch.position = graph.size * Vector2(0.6, 0.68)
	graph._gui_input(touch)
	_check(practice._read_range() == Vector2i(4528, 13585), "Dragging the end preserves the start")
	practice._editor.get_node("%From/Edit/Later").pressed.emit()
	_check(practice._read_range().x == 4628, "Nudge by 100 ms without losing precision")
	await _capture("practice")
	practice._range(5.0, 5.01)
	touch.pressed = true
	touch.position = Vector2(graph.size.x * 5.0 / graph.duration, graph.size.y * 0.73)
	graph._gui_input(touch)
	touch.pressed = false
	touch.position.x = graph.size.x * 0.5
	graph._gui_input(touch)
	_check(practice._read_range() == Vector2i(5000, roundi(graph.duration * 500)),
		"Touch the lower grip to move B even when A is directly above it")
	for down in [true, false]:
		touch.pressed = down
		touch.position = graph.size * Vector2(0.3, 0.5)
		graph._gui_input(touch)
	practice._editor.get_node("%From/Edit/Mark").pressed.emit()
	_check(practice._read_range().x == roundi(graph.duration * 300), "Tap and mark A without audio")
	await _rests(practice, chart_profile)
	practice._start.value = 1
	practice._stop.value = 1
	tools.actions.get_child(1).pressed.emit()
	_check(tools.visible and tools.get_node("Panel/Column/Status").visible, "empty range rejected")
	tools.actions.get_child(0).pressed.emit()
	_check(practice._start.value == 0 and is_equal_approx(practice._stop.value, 22.641), "full range")
	tools.close()
	key.keycode = KEY_F3
	root.push_input(key, true)
	var options := {}
	for item in tools.items.get_children():
		if item is Button:
			options[item.text] = item
	_check(options.has("edit.selected") and options.has("select.practice"), "chart actions available")
	options["select.practice"].pressed.emit()
	_check(tools.visible and practice._stop.value > 22.6, "practice from options")
	var launches := []
	select.chosen.disconnect(page._begin)
	select.chosen.connect(func(index: int, details: Dictionary): launches.append([index, details]))
	practice._start.value = 3.456
	practice._stop.value = 10
	practice._loop.button_pressed = true
	key.keycode = KEY_ENTER
	root.push_input(key, true)
	key.pressed = false
	root.push_input(key, true)
	_check(launches.size() == 1 and launches[0][0] == data.index and launches[0][1].from == 3456
			and launches[0][1].to == 10000 and launches[0][1].loop and not data.has("from"),
			"practice sends a single range without changing normal play")
	var edits := []
	select.edit_requested.disconnect(page._edit)
	select.edit_requested.connect(func(index: int): edits.append(index))
	select._options()
	for item in tools.items.get_children():
		if item is Button and item.text == "edit.selected":
			item.pressed.emit()
			break
	_check(not tools.visible and edits == [data.index], "edit the selected chart from the options menu")
	var density := PackedByteArray()
	for i in 120:
		density.append(roundi(20 + 146 * absf(sin(i * .063)) + 85 * absf(sin(i * .65))))
	studio.paused({"watch": true, "speed": 1.0, "at": 8200.0, "end": 73200, "replay_density": density}, false)
	_check(sheet.actions.get_child_count() == 6, "replay speeds")
	var seek: Control = sheet.items.get_child(0)
	seek.get_node("%Forward").pressed.emit()
	_check(seek.target() == 18200 and seek.moved(), "preview a ten-second seek")
	seek.get_node("%Seek").value = 15250
	_check(seek.get_node("%Time").text.begins_with("0:15.250"), "replay timestamp")
	await _capture("replay-controls")
	sheet.close()
	var bins := PackedInt32Array()
	var points := PackedFloat64Array()
	for i in 41:
		bins.append(roundi(38.0 * exp(-pow((i - 21) / 5.5, 2))))
		points.append(0.94 + 0.015 * sin(i * 0.3) + i * 0.001)
	select.hide()
	var analysis := page.get_node("Overlay/Report")
	page._state = "results"
	page.get_node("Overlay").show()
	studio.report({"previous": 820000, "score": 853321, "personal": 92.0, "accuracy": 97.3,
		"practice": false, "watched": false, "early": 102, "late": 124, "median": 6, "mean": 3.8,
		"hits": 234, "suggestion": 6, "spread": 24.0, "histogram": bins, "curve": points, "stars": 3.25,
		"warning": "", "replay": "test", "index": 0, "chart": "studio-test"}, false)
	await process_frame
	await process_frame
	var buttons: Array = analysis.actions.get_children()
	_check(analysis.visible and not sheet.visible and buttons.size() == 3 and buttons[0].text == "studio.watch"
		and buttons[1].text == "take.export" and buttons[2].text == tr("studio.correct") % 6, "analysis actions")
	await _capture("analysis")
	key.keycode = KEY_ESCAPE
	key.pressed = true
	root.push_input(key, true)
	_check(not analysis.visible and page.card.visible, "Escape restores the result")
	page.get_node("Overlay").hide()
	page._state = "select"
	select.show()
	var skill_rows := []
	for name in ["Jumpstream", "Handstream", "LN", "JackSpeed"]:
		var i := skill_rows.size()
		var history: PackedFloat64Array = [
			PackedFloat64Array([3.11, 3.16, 3.09, 3.21, 3.36, 3.31, 3.49, 3.65]),
			PackedFloat64Array([3.05, 3.1, 3.07, 3.1, 3.22, 3.14, 3.24, 3.3]),
			PackedFloat64Array([3.07, 2.9, 2.97, 3.12, 3.18, 3.05, 3.09, 3.04]),
			PackedFloat64Array([2.5, 2.6, 2.64, 2.58, 2.43, 2.56, 2.29, 2.41])][i]
		skill_rows.append({"name": name, "plays": 8, "charts": 7 - i, "accuracy": 98.71 - i * 1.27, "rating": history[-1],
			"highlight": 1 if name == "Jumpstream" else (-1 if name == "JackSpeed" else 0),
			"trend": history, "latest": "Test"})
	var profile := page.get_node("Profile")
	var skills := {"skills4": skill_rows, "skills7": [], "star_system": "Sunny"}
	profile._skills(skills, "", 4)
	var view := profile.get_node("View")
	_check(view.items.get_child_count() == 6 and view.actions.get_child_count() == 3, "pattern groups")
	await _capture("skills")
	view.actions.get_child(2).pressed.emit()
	_check(view.items.get_child_count() == 0 and view.get_node("Panel/Column/Status").visible, "empty 7K history")
	view.close()
	page.queue_free()
	await process_frame
	print("Practice and analysis UI checks: ", errors, " errors")
	quit(int(errors != 0))
