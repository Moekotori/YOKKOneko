extends SceneTree
## Windows silent round. Use the engine keyboard path so all input stays inside the viewport.

func _initialize() -> void:
	_run.call_deferred()

func _key(code: Key, down: bool) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = code
	event.pressed = down
	root.push_input(event, true)

func _fixture() -> String:
	var pcm := PackedByteArray()
	pcm.resize(16000)
	var sample := AudioStreamWAV.new()
	sample.format = AudioStreamWAV.FORMAT_16_BITS
	sample.mix_rate = 8000
	sample.data = pcm
	sample.save_to_wav("user://quiet.wav")
	var path := ProjectSettings.globalize_path("user://test_5B_HD.bytes")
	var data := PackedByteArray()
	# One instrument, a center hold, both side tracks and a delayed backing cue.
	var events := {2: 192, 5: 96, 9: 288, 14: 24}
	var trailer := 8 + 67 + 15 * 74 + events.size() * 13
	data.resize(trailer + 26)
	data.encode_u32(4, trailer)
	data.encode_u16(8, 1)
	var name := "quiet.wav".to_ascii_buffer()
	for i in name.size():
		data[11 + i] = name[i]
	var position := 8 + 67
	for track in 15:
		position += 74
		if not events.has(track):
			continue
		data.encode_u32(position - 4, 1)
		data.encode_u32(position, events[track])
		data[position + 4] = 1
		data.encode_u16(position + 5, 1)
		data[position + 7] = 127
		data.encode_u16(position + 10, 48 if track == 5 else 6)
		position += 13
	data.encode_u16(trailer, 1)
	data.encode_u16(trailer + 2, 15)
	data.encode_u16(trailer + 4, 192)
	data.encode_float(trailer + 6, 120.0)
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_buffer(data)
	file.close()
	return path

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND"):
		printerr("Isolate APPDATA and set NEKO_ISOLATED_ROUND first")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	var limit := Time.get_ticks_msec() + 6000
	await app._enter_play(_fixture())
	var page := app.get_node("Play")
	var selection := page.get_node("Select")
	while (selection._chart.is_empty() or selection._busy()) and Time.get_ticks_msec() < limit:
		await process_frame
	var chart: Dictionary = selection._chart.duplicate()
	if chart.get("format") != "DJMAX" or chart.lanes != 7 or chart.holds != 1 or chart.taps != 2:
		printerr("DJMAX selection failed ", chart)
		quit(1)
		return
	page.shortcuts.values.center_alt[0] = KEY_V
	page._bind_keys(page.shortcuts)
	page.get_node("Round").RawInputEnabled = false
	page._begin(chart.index, chart)
	while page._state not in ["playing", "error"] and Time.get_ticks_msec() < limit:
		await process_frame
	if page._state != "playing":
		printerr("DJMAX round failed ", page.get_node("Overlay/Card/Details").text)
		quit(1)
		return
	await process_frame
	var field := page.get_node("Field")
	var passed := true
	for pair in [[KEY_SPACE, KEY_V], [KEY_V, KEY_SPACE]]:
		_key(pair[0], true)
		passed = passed and field.LanePressed(3)
		_key(pair[1], true)
		_key(pair[0], false)
		passed = passed and field.LanePressed(3)
		_key(pair[1], false)
		passed = passed and not field.LanePressed(3)
	page.get_node("Round").Leave()
	while page._state != "select" and Time.get_ticks_msec() < limit:
		await process_frame
	passed = passed and page._state == "select"
	print("DJMAX 5B center key handoff ", passed)
	quit(0 if passed else 1)
