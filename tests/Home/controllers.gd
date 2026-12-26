extends SceneTree
## Simulated Godot devices. No user profile is written or real MIDI port required.
const Profile := preload("res://app/shortcuts.gd")
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		errors += 1
		printerr(label)

func _button(number: JoyButton, down: bool, device := 0) -> void:
	var event := InputEventJoypadButton.new()
	event.device = device
	event.button_index = number
	event.pressed = down
	root.push_input(event, true)

func _axis(value: float) -> void:
	var event := InputEventJoypadMotion.new()
	event.axis = JOY_AXIS_LEFT_X
	event.axis_value = value
	root.push_input(event, true)

func _midi(note: int, velocity: int, channel := 0, message := MIDI_MESSAGE_NOTE_ON) -> void:
	var event := InputEventMIDI.new()
	event.channel = channel
	event.message = message
	event.pitch = note
	event.velocity = velocity
	event.controller_number = note
	event.controller_value = velocity
	root.push_input(event, true)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var panel = load("res://pages/settings/shortcuts.tscn").instantiate()
	root.add_child(panel)
	var editor = panel.get_node("%DeviceKeys")
	await process_frame
	panel._buttons["4K"][0].pressed.emit()
	_button(JOY_BUTTON_A, true)
	_button(JOY_BUTTON_A, false)
	_check(editor.visible and editor.draft.hid["4K"][0] != "", "HID from keyboard cap")
	_check(panel._draft == Profile.DEFAULTS and not panel.profile.modified(), "Learning is additive and remains a draft")
	editor.get_node("%Chain").button_pressed = true
	editor.capture("4K", 1)
	_axis(0.22)
	_check(editor.index == 1 and editor.target == "4K", "Ignore stick drift")
	_axis(.8)
	_axis(.5)
	_axis(.8)
	_check(editor.index == 2, "Hysteresis during learning")
	_axis(-.8)
	_axis(0)
	_button(JOY_BUTTON_A, true, 1)
	_button(JOY_BUTTON_A, false, 1)
	_check(editor.target == "" and editor.draft.hid["4K"][0] != editor.draft.hid["4K"][3], "Same button on another controller")
	editor.get_node("%Chain").button_pressed = false
	var first: String = editor.draft.hid["4K"][0]
	editor.capture("4K", 3)
	_button(JOY_BUTTON_A, true)
	_button(JOY_BUTTON_A, false)
	_check(editor.draft.hid["4K"][3] == first and editor.draft.hid["4K"][0] != "", "HID swap")
	editor.capture("pause", 0)
	_button(JOY_BUTTON_A, true)
	_button(JOY_BUTTON_A, false)
	_check(panel.get_node("%Apply").disabled, "Lane versus command conflict")
	editor.capture("pause", 0)
	editor.get_node("%Clear").pressed.emit()
	_check(not panel.get_node("%Apply").disabled, "Clear binding")
	_check(Profile.device_problem(editor.draft.hid, 0) == "4K", "Scratch axis reserved")
	editor.select("midi")
	editor.get_node("%Chain").button_pressed = true
	editor.capture("7K", 0)
	_midi(60, 0)
	_midi(60, 30, 0, MIDI_MESSAGE_AFTERTOUCH)
	_check(editor.index == 0, "Ignore velocity zero and pressure")
	_midi(60, 1)
	_midi(60, 127)
	_check(editor.index == 1, "Soft hit and duplicate note")
	_midi(60, 0)
	_midi(60, 90, 9)
	_midi(60, 5, 9, MIDI_MESSAGE_NOTE_OFF)
	_midi(64, 127, 1, MIDI_MESSAGE_CONTROL_CHANGE)
	_midi(64, 0, 1, MIDI_MESSAGE_CONTROL_CHANGE)
	_check(editor.index == 3 and editor.draft.midi["7K"][0] != editor.draft.midi["7K"][1], "Channel and pedal")
	editor.cancel()
	_check(editor._caps["7K"][0].text == "C4 · 1" and editor._caps["7K"][2].text == "CC64 · 2", "MIDI labels")
	for locale in ["en", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		await process_frame
		var card: Rect2 = panel.get_node("Card").get_global_rect()
		_check(card.encloses(panel.get_node("%Apply").get_global_rect()) and card.size.x <= 1121, "Layout " + locale)
		if DisplayServer.get_name() != "headless":
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("user://controllers-" + locale + ".png")
	var temp := FileAccess.create_temp(FileAccess.READ_WRITE, "neko-devices", "cfg")
	var path := temp.get_path_absolute()
	temp.close()
	var profile := Profile.new()
	_check(profile.apply(panel._draft, "osu", path, false, -1, editor.draft), "Save")
	var restored := Profile.new()
	restored.restore(path)
	_check(restored.devices == editor.draft and restored.modified() and restored.values == Profile.DEFAULTS, "Restore both device types")
	_check(restored.device_row("midi", 6, [])[1] == editor.draft.midi["7K"][1], "5K plus scratch")
	for width in Profile.WIDTHS:
		_check(restored.device_row("hid", width, Profile.ROUND).size() == width + Profile.ROUND.size(), "Layout %s" % width)
	var prefs := ConfigFile.new()
	prefs.load(path)
	prefs.set_value("hid", "4K", ["junk", "", "", ""])
	prefs.save(path)
	restored.restore(path)
	_check(restored.devices.hid["4K"][0] == "" and restored.devices.midi == editor.draft.midi, "Reject malformed row independently")
	panel.reset_keys()
	_check(not Profile.Devices.any(editor.draft) and profile.modified(), "Reset does not mutate saved profile")
	panel.queue_free()
	await process_frame
	print("Controller binding checks: %d errors" % errors)
	quit(1 if errors else 0)
