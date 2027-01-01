extends SceneTree
## Isolated Windows silent smoke check. Exercise scene input with the Godot fallback.
var page: Control
var limit: int
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		printerr(message)
		errors += 1

func _state(target: String) -> bool:
	while page._state != target and page._state != "error" and Time.get_ticks_msec() < limit:
		await process_frame
	if page._state == target:
		return true
	printerr("BMS ", page._state, " ", page.get_node("Overlay/Card/Details").text)
	quit(1)
	return false

func _key(code: Key, down: bool) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = code
	event.pressed = down
	root.push_input(event, true)

func _switch_deck(active: int, target: int) -> void:
	var menu := page.get_node("PauseMenu")
	var picker: Control = menu.skin_picker
	var options: BaseButton = menu.get_node("%Options")
	_check(options.is_visible_in_tree(), "pause skin action for DP")
	options.pressed.emit()
	while picker._busy and Time.get_ticks_msec() < limit:
		await process_frame
	var list: ItemList = picker.list
	if list.item_count != 4 or not list.is_selected(active):
		_check(false, "expected four built-in skins with active selection")
		picker.close()
		return
	var item: Dictionary = list.get_item_metadata(1)
	_check(item.name == "ORBIT" and item.format == "BMS", "default BMS skin")
	_check(list.get_item_metadata(2).name == "aerial", "centred BMS skin")
	_check(list.get_item_metadata(3).name == "GenericTheme", "alternative BMS skin")
	list.select(target)
	list.item_selected.emit(target)
	while picker._busy and Time.get_ticks_msec() < limit:
		await process_frame
	_check(picker.get_node("%Mode").text == "14K+2S", "picker follows the current deck")
	_check(picker.display.values().top == 12 and is_equal_approx(picker.display.values().cut, .3),
		"pause uses the covers and trim applied in song select")
	picker.get_node("%Apply").pressed.emit()
	while picker._busy and Time.get_ticks_msec() < limit:
		await process_frame
	_check(not picker.visible and page._state == "paused", "switch inside pause")

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND"):
		printerr("Set NEKO_ISOLATED_ROUND and isolate APPDATA first")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	limit = Time.get_ticks_msec() + 7000
	var pcm := PackedByteArray()
	pcm.resize(8000)
	var sample := AudioStreamWAV.new()
	sample.format = AudioStreamWAV.FORMAT_16_BITS
	sample.mix_rate = 8000
	sample.data = pcm
	sample.save_to_wav("user://quiet.wav")
	var path := ProjectSettings.globalize_path("user://decks.bme")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("#TITLE Decks\n#PLAYER 3\n#WAV01 quiet.wav\n#00016:01\n#00029:01\n#00066:0101\n")
	file.close()
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	await app._enter_play(path)
	page = app.get_node("Play")
	var selection := page.get_node("Select")
	while (selection._chart.is_empty() or selection._busy()) and Time.get_ticks_msec() < limit:
		await process_frame
	if selection._chart.is_empty():
		printerr("BMS not selected")
		quit(1)
		return
	var chart: Dictionary = selection._chart.duplicate()
	_check(chart.get("layout") == "14K+2S" and chart.get("lanes") == 16, "DP layout in catalog")
	var picker := page.get_node("SkinPicker")
	selection.bars.get_node("Footer/Skins").pressed.emit()
	while picker._busy and Time.get_ticks_msec() < limit:
		await process_frame
	_check(picker.visible and picker.get_node("%Mode").text == "14K+2S" and picker.list.is_selected(1),
		"song picker follows the deck and offers ORBIT")
	picker.display.get_node("Top").value = 12
	picker.display.get_node("Cut").value = .3
	picker.get_node("%Apply").pressed.emit()
	while picker._busy and Time.get_ticks_msec() < limit:
		await process_frame
	_check(not picker.visible and selection.can_process() and selection._chart.index == chart.index,
		"return to the selected BMS difficulty")
	var field := page.get_node("Field")
	field.ScratchAxis = 0
	page.get_node("Round").RawInputEnabled = false
	page._begin(chart.index, chart)
	if not await _state("playing"):
		return
	await process_frame
	for widget in ["Heading", "Version", "Modifiers", "Speed", "Retry", "Pause"]:
		_check(not field.has_node(widget), "no gameplay overlay for " + widget)
	_check(field.get_node("Score").scale.x < .75 and field.get_node("Accuracy").visible, "compact score")
	var dim := preload("res://app/play_visuals.gd").DEFAULT_DIM / 100.0
	_check(is_equal_approx(page.get_node("Shade").color.a, dim), "default gameplay dim")
	_key(KEY_A, true)
	_key(KEY_APOSTROPHE, true)
	_check(field.LanePressed(0) and field.LanePressed(15), "independent discs")
	_key(KEY_A, false)
	_check(not field.LanePressed(0) and field.LanePressed(15), "left release")
	_key(KEY_APOSTROPHE, false)
	var touch := InputEventScreenTouch.new()
	touch.pressed = true
	# Inside the wider right disc, to the left of the midpoint between key centres.
	var deck: Rect2 = field.HudBounds("PlayArea")
	_check(deck.end.x < field.size.x * .60, "double play reserves a BGA window")
	touch.position = field.get_global_transform_with_canvas() * Vector2(deck.end.x - 93, field.size.y / 2)
	root.push_input(touch, true)
	_check(field.LanePressed(15), "touch on right disc")
	touch.pressed = false
	touch.canceled = true
	root.push_input(touch, true)
	_check(not field.LanePressed(15), "touch canceled")
	var wheel := InputEventMouseButton.new()
	wheel.button_index = MOUSE_BUTTON_WHEEL_UP
	wheel.pressed = true
	root.push_input(wheel, true)
	_check(field.LanePressed(0), "wheel pulse")
	for value in [0.98, -0.98, -0.94]:
		var rotation := InputEventJoypadMotion.new()
		rotation.axis = JOY_AXIS_LEFT_Y
		rotation.axis_value = value
		root.push_input(rotation, true)
	_check(field.LanePressed(15), "wrapped controller motion")
	await create_timer(.16).timeout
	_check(not field.LanePressed(0) and not field.LanePressed(15), "idle release")
	_key(KEY_A, true)
	var score: Label = field.get_node("Score")
	var pause_touch := InputEventScreenTouch.new()
	pause_touch.pressed = true
	pause_touch.position = score.get_global_transform_with_canvas() * (score.size / 2)
	root.push_input(pause_touch, true)
	if not await _state("paused"):
		return
	await _switch_deck(1, 2)
	_check(absf(field.HudBounds("PlayArea").get_center().x - field.size.x / 2) < 1, "aerial centred")
	await _switch_deck(2, 3)
	_check(not field.has_node("Pause") and not field.has_node("Speed"), "clean GenericTheme HUD")
	await _switch_deck(3, 0)
	await _switch_deck(0, 1)
	page._continue()
	if not await _state("playing"):
		return
	_check(not field.LanePressed(0), "stale scratch after pause")
	_check(not field.has_node("Pause") and not field.has_node("Speed"), "clean HUD after resume")
	page.get_node("Round").Leave()
	if not await _state("select"):
		return
	page.shortcuts.auto_scratch = true
	page._bind_keys(page.shortcuts)
	var automatic: Dictionary = page.get_node("Catalog").Level(0, 0)
	_check(automatic.get("auto_scratch") and automatic.lanes == 14 and automatic.taps == 1 and automatic.holds == 0, "auto-scratch count")
	page._begin(automatic.index, automatic)
	if not await _state("playing"):
		return
	_check(page.get_node("Round").LayoutName() == "14K AUTO-SCR", "auto-scratch round")
	page.get_node("Round").Leave()
	if not await _state("select"):
		return
	print("BMS DP scene: %d errors" % errors)
	quit(1 if errors else 0)
