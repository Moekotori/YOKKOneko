extends SceneTree
## Drive the real home scene with a deterministic playback position and no audio device.
const Profile := preload("res://app/shortcuts.gd")
var errors := 0

class MusicOutput extends Node:
	@warning_ignore("unused_signal")
	signal finished
	@warning_ignore("unused_signal")
	signal state_changed
	var stream: AudioStream
	var volume_db := 0.0
	var playing := false
	var stream_paused := false
	var seconds := 0.0

	func play() -> void:
		playing = true
		stream_paused = false
		seconds = 0.0

	func get_playback_position() -> float:
		return seconds

	func seek_track(position: float) -> void:
		seconds = position

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		errors += 1

func _key(code: Key, echo := false, ctrl := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.ctrl_pressed = ctrl
	event.pressed = true
	event.echo = echo
	root.push_input(event, true)
	event.pressed = false
	event.echo = false
	root.push_input(event, true)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var home: Control = load("res://pages/home/home.tscn").instantiate()
	root.add_child(home)
	home.settings.shortcuts = Profile.new()
	var output := MusicOutput.new()
	home.add_child(output)
	home.player.set_level(0.0, true)
	home.player.bind_output(output)
	home.player.select(0)
	_key(KEY_F5, true)
	_key(KEY_F5, false, true)
	_check(home.player.index == 0, "Ignore key repeat and modified function keys")
	_key(KEY_F5)
	_check(home.player.index == 1, "F5 advances the home player")
	_key(KEY_F3)
	_check(output.stream_paused, "F3 pauses")
	output.seconds = 5.0
	_key(KEY_F1)
	_check(output.seconds == 0.0 and output.stream_paused and home.player.index == 1,
		"Previous at five seconds rewinds without losing the pause")
	_key(KEY_MEDIAPLAY)
	_check(not output.stream_paused, "Media play continues the paused track")
	output.seconds = 4.999
	_key(KEY_MEDIAPREVIOUS)
	_check(home.player.index == 0, "Previous before five seconds changes tracks")
	_key(KEY_MEDIANEXT)
	output.seconds = 6.0
	home.player.get_node("Previous").pressed.emit()
	_check(output.seconds == 0.0 and home.player.index == 1, "Previous button uses the same cutoff")
	_key(KEY_F1)
	_check(home.player.index == 0, "Second previous goes back a track")
	home.settings.shortcuts.values.playback = [KEY_F5]
	_key(KEY_F5)
	_check(output.stream_paused and home.player.index == 0, "Custom bindings take priority over music aliases")

	home.hide()
	_key(KEY_MEDIANEXT)
	_check(home.player.index == 0, "The hidden home player cannot steal media keys")
	home.queue_free()
	await process_frame
	print("Home music controls: %d errors" % errors)
	quit(errors)
