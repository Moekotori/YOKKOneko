extends SceneTree
## Headless Windows silent round with a temporary APPDATA, no physical inputs.
var page: Control
var deadline: int
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		printerr(message)
		errors += 1

func _state(name: String) -> bool:
	while page._state != name and page._state != "error" and Time.get_ticks_msec() < deadline:
		await process_frame
	if page._state == name:
		return true
	printerr("Expected ", name, ", got ", page._state, " ", page.get_node("Overlay/Card/Details").text)
	quit(1)
	return false

func _pad(button: JoyButton, down: bool) -> void:
	var event := InputEventJoypadButton.new()
	event.button_index = button
	event.pressed = down
	root.push_input(event, true)

func _axis(value: float) -> void:
	var event := InputEventJoypadMotion.new()
	event.axis = JOY_AXIS_LEFT_Y
	event.axis_value = value
	root.push_input(event, true)

func _note(velocity: int, channel := 0, number := 60) -> void:
	var event := InputEventMIDI.new()
	event.message = MIDI_MESSAGE_NOTE_ON
	event.pitch = number
	event.velocity = velocity
	event.channel = channel
	root.push_input(event, true)

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND") or DisplayServer.get_name() != "headless":
		printerr("Use headless, isolate APPDATA and set NEKO_ISOLATED_ROUND=1")
		quit(1)
		return
	deadline = Time.get_ticks_msec() + 6500
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	var home := app.get_node("Home")
	home._level(0.0, true, false)
	var bindings: Dictionary = home.settings.shortcuts.devices
	for row in ["4K", "7K"]:
		bindings.hid[row][0] = "B0:0:HID #1"
		bindings.hid[row][1] = "+1:0:HID #1"
		bindings.hid[row][2] = "-1:0:HID #1"
		bindings.midi[row][0] = "N60:0:MIDI #1"
		bindings.midi[row][3] = "N60:9:MIDI #1"
	bindings.hid.pause[0] = "B1:0:HID #1"
	bindings.midi.retry[0] = "N36:2:MIDI #1"
	await app._enter_play("@builtin")
	page = app.get_node("Play")
	var selection := page.get_node("Select")
	while (selection._chart.is_empty() or selection._busy()) and Time.get_ticks_msec() < deadline:
		await process_frame
	if selection._chart.is_empty():
		printerr("Built-in chart missing")
		quit(1)
		return
	var chart: Dictionary = selection._chart.duplicate()
	page._begin(chart.index, chart)
	if not await _state("playing"):
		return
	var field := page.get_node("Field")
	_pad(JOY_BUTTON_A, true)
	_check(field.LanePressed(0), "HID down")
	_note(1)
	_note(20, 9)
	_pad(JOY_BUTTON_A, false)
	_check(field.LanePressed(0) and field.LanePressed(3), "Mixed hold and channel isolation")
	_note(0)
	_check(not field.LanePressed(0) and field.LanePressed(3), "Velocity zero")
	_note(0, 9)
	_axis(.8)
	_axis(.45)
	_check(field.LanePressed(1) and not field.LanePressed(3), "Axis held")
	_axis(-.9)
	_check(not field.LanePressed(1) and field.LanePressed(2), "Immediate reversal")
	_pad(JOY_BUTTON_B, true)
	_pad(JOY_BUTTON_B, false)
	if not await _state("paused"):
		return
	_pad(JOY_BUTTON_B, true)
	_pad(JOY_BUTTON_B, false)
	if not await _state("playing"):
		return
	_check(not field.LanePressed(2), "Resume clears stale hold")
	_note(60)
	_note(127, 2, 36)
	_check(page._state == "loading", "MIDI retry command")
	if not await _state("playing"):
		return
	_check(not field.LanePressed(0), "Retry clears MIDI")
	page.get_node("Round").Leave()
	if not await _state("select"):
		return
	print("Controller round: %d errors" % errors)
	quit(1 if errors else 0)
