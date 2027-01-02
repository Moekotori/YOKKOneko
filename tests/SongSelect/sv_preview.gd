extends SceneTree
## Read a silent 7K chart through the normal Windows preview player and inspect the rendered notes.

const MAP := """Mode: Keys7
Title: Glass Current
Artist: Neko
Creator: YOKKO
DifficultyName: Refraction
AudioFile: quiet.wav
TimingPoints: [{Bpm: 120}]
BPMDoesNotAffectScrollVelocity: true
InitialScrollVelocity: 1
TimingGroups:
  Stop: !ScrollGroup
    InitialScrollVelocity: 1
    ScrollVelocities: [{StartTime: 500, Multiplier: 0}, {StartTime: 1000, Multiplier: 1}]
  Back: !ScrollGroup
    InitialScrollVelocity: -1
  Fold: !ScrollGroup
    InitialScrollVelocity: 1
    ScrollVelocities: [{StartTime: 1500, Multiplier: -1}, {StartTime: 2000, Multiplier: 1}]
  Lens: !ScrollGroup
    InitialScrollVelocity: 1
    ScrollSpeedFactors: [{Multiplier: 1}, {StartTime: 1000, Multiplier: 0.5}, {StartTime: 2000, Multiplier: -1}]
  Fast: !ScrollGroup
    InitialScrollVelocity: 2.25
HitObjects:
- {Lane: 4, StartTime: 400, EndTime: 2300, TimingGroup: Fold}
- {Lane: 3, StartTime: 1040, TimingGroup: Back}
- {Lane: 6, StartTime: 1200, TimingGroup: Fast}
- {Lane: 1, StartTime: 1450, TimingGroup: Stop}
- {Lane: 2, StartTime: 1450}
- {Lane: 7, StartTime: 1660, EndTime: 2110}
- {Lane: 5, StartTime: 1700, TimingGroup: Lens}
- {Lane: 3, StartTime: 1830}
- {Lane: 1, StartTime: 1980}
- {Lane: 2, StartTime: 2120}
- {Lane: 6, StartTime: 2210}
- {Lane: 4, StartTime: 2480}
- {Lane: 7, StartTime: 4100}
- {Lane: 2, StartTime: 6800}
"""

var _errors := 0
var _deadline: int
var _field: Control
var _transport: Control
var _badge: Label

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _wait(condition: Callable, label: String) -> bool:
	while not condition.call() and Time.get_ticks_msec() < _deadline:
		await process_frame
	if condition.call():
		return true
	push_error("%s (focus %s, paused %s, position %.2f) %s" % [label, _transport._activity.focused,
		_transport._paused, _field._now, _transport._error])
	quit(1)
	return false

func _source() -> String:
	var folder := OS.get_user_data_dir().path_join("preview-%s" % OS.get_process_id())
	DirAccess.make_dir_recursive_absolute(folder)
	var wave := AudioStreamWAV.new()
	wave.format = AudioStreamWAV.FORMAT_16_BITS
	wave.mix_rate = 16000
	var bytes := PackedByteArray()
	bytes.resize(16000 * 2 * 8)
	wave.data = bytes
	wave.save_to_wav(folder.path_join("quiet.wav"))
	var path := folder.path_join("refraction.qua")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(MAP)
	file.close()
	return path

func _seek(ms: float) -> bool:
	# The isolated window need not own the user's desktop focus to receive test input.
	_transport.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_transport.get_node("Seek").seek_requested.emit(ms / 8000.0)
	var arrived := func() -> bool:
		var audio: Node = _transport._preview
		return not audio.Busy() and audio.Paused() and absf(audio.Position() * 1000.0 - ms) < 1.0 \
			and absf(_field._now - ms) < 1.0
	return await _wait(arrived, "Paused seek failed at %s" % ms)

func _pixel(frame: Image, lane: int, distance: float, inset := 4.0) -> Color:
	var line := _field.size.y * (402.0 / 480.0)
	var local := Vector2((lane + .5) * _field.size.x / 7, line - distance * line / _field.window_ms - inset)
	var screen: Vector2 = _field.get_global_transform_with_canvas() * local
	return frame.get_pixelv(Vector2i(screen * Vector2(frame.get_size()) / root.get_visible_rect().size))

func _frame(ms: float, name: String, constant := false) -> void:
	if DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	var frame := root.get_texture().get_image()
	frame.save_png("user://" + name + ".png")
	if constant:
		_check(_pixel(frame, 0, 550).r > .89 and _pixel(frame, 1, 550).r > .89,
			"CS aligns simultaneous heads from different groups")
		_check(_pixel(frame, 2, 140).r > .89 and _pixel(frame, 2, -140).r < .35,
			"CS removes reverse motion")
		return
	for point: Vector2 in [Vector2(0, 450), Vector2(1, 1450 - ms),
			Vector2(4, (1700 - ms) * (1 - ms / 2000)), Vector2(5, (1200 - ms) * 2.25)]:
		_check(_pixel(frame, int(point.x), point.y).r > 0.89, "%s missing head %s" % [name, point])
	_check(_pixel(frame, 0, 1450 - ms).r < .35, name + " stationary head also drawn at constant speed")
	if ms == 900:
		_check(_pixel(frame, 2, -140).r > .89, name + " reverse head below the line")
		_check(_pixel(frame, 3, 520).r > .3 and _pixel(frame, 3, 650).r < .3,
			name + " folded body extends past its tail")

func _toggle_cs(mods: Control, enabled: bool, button: BaseButton = null) -> bool:
	var previous: RefCounted = _field._projection
	var before: float = _field._now
	if button:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = button.get_global_rect().get_center()
		event.pressed = true
		root.push_input(event, true)
		event.pressed = false
		root.push_input(event, true)
		_check(button.active == enabled and mods.summary().nsv == enabled, "NSV and Mods agree")
	else:
		mods.model.ToggleMod("constant-speed")
		mods.applied.emit(mods.summary())
	var ready := func() -> bool:
		return _field._projection != null and _field._projection != previous and _transport._duration > 0
	if not await _wait(ready, "Missing replacement projection"):
		return false
	_check(_transport.get_node("Seek").data.low.is_empty() == enabled, "Trace follows CS")
	_check(_badge.visible, "Original SV badge stays visible while ratings reload")
	if button:
		_check(_transport._paused and _field._now == before, "NSV keeps the paused position")
		await create_timer(0.18).timeout
	if not _transport._paused:
		_transport.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
		_transport.toggle()
		if not await _wait(func(): return _transport._paused, "Pause after mod change"): return false
	return await _seek(900)

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND") or not OS.has_feature("windows"):
		push_error("Windows, temporary APPDATA and NEKO_ISOLATED_ROUND=1 required")
		quit(1)
		return
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	_deadline = Time.get_ticks_msec() + 5000
	var audio := preload("res://app/WindowsAudio.cs").new()
	root.add_child(audio)
	audio.SetGain(0.0)
	var play: Control = preload("res://pages/play/play.tscn").instantiate()
	root.add_child(play)
	play.open(audio, {"mode": 0, "id": "", "hz": 48000, "frames": 0}, {}, _source())
	var page: Control = play.get_node("Select")
	var keys: BaseButton = page.info.get_node("Scores/Keys")
	_transport = page.bars.player
	_field = keys.get_node("Lanes")
	_badge = page.info.get_node("Info/Stats/SV")
	if not await _wait(func(): return _field._projection != null and _field._now > 0 and _transport._duration > 0,
			"No chart or playback clock"):
		return
	_check(_field.is_visible_in_tree() and _field._lanes.is_empty(), "SV view needs only its projection")
	_transport.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_transport.toggle()
	if not await _wait(func(): return _transport._paused, "Pause failed"):
		return
	if not await _seek(700): return
	await _frame(700, "sv-700")
	if not await _seek(900): return
	await _frame(900, "sv-900")
	keys.button_pressed = true
	await process_frame
	_check(keys.button_pressed and not page.info.get_node("Info").visible, "Expand")
	await _frame(900, "sv-expanded")
	if not await _seek(700): return
	await _frame(700, "sv-rewind")
	keys.button_pressed = false
	var nsv: BaseButton = page.bars.get_node("Footer/NSV")
	if not await _wait(func(): return nsv.visible and not nsv.disabled, "Missing NSV button"): return
	if not await _toggle_cs(play.get_node("Mods"), true, nsv): return
	await _frame(900, "sv-nsv", true)
	if not await _toggle_cs(play.get_node("Mods"), false, nsv): return
	await _frame(900, "sv-original")
	if not await _toggle_cs(play.get_node("Mods"), true): return
	_check(nsv.active, "Mod panel CS also highlights NSV")
	await _frame(900, "sv-constant", true)
	if not await _toggle_cs(play.get_node("Mods"), false): return
	await _frame(900, "sv-restored")
	print("7K SV preview with paused seeks: %d errors" % _errors)
	quit(int(_errors != 0))
