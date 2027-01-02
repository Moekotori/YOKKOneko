extends SceneTree
## Exercise the actual card and transport without a library or audio endpoint.

class Preview extends Node:
	@warning_ignore("unused_signal")
	signal PatternReady(index: int, lanes: Array, density: PackedByteArray)
	var seconds := 0.0
	var paused := false
	var busy := false
	func ExclusivePreview() -> bool: return false
	func Busy() -> bool: return busy
	func Paused() -> bool: return paused
	func Position() -> float: return seconds
	func Duration() -> float: return 180.0
	func Listen(_index: int) -> void: pass
	func ErrorMessage() -> String: return ""
	func RequestPattern(_index: int, _duration: float) -> void: pass

var _errors := 0
var _updates := 0
var _last := -1.0
var _wave_draws := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, description: String) -> void:
	if not ok:
		push_error(description)
		_errors += 1

func _run() -> void:
	_travel()
	_clock()
	await _preview()
	print("Song motion checks, ", _errors, " errors")
	quit(int(_errors != 0))

func _travel() -> void:
	var card := preload("res://pages/song_select/song_card.tscn").instantiate()
	root.add_child(card)
	var mover := card.get_node("Motion")
	var target := Vector2(60, 380)
	mover.move_to(target, 1.0, false, true, 0, false)
	mover.move_to(target - Vector2(0, 121), 0.94, true, false, -1, false)
	mover._process(0.05)
	var middle: Vector2 = card.position
	_check(middle.y > 259 and middle.y < 380, "card glides towards its target")
	mover.move_to(target, 1.0, true, false, 0, false)
	_check(card.position == middle, "retargeting keeps the current position")
	mover._process(0.001)
	_check(card.position.y < middle.y, "retargeting preserves velocity")
	mover._process(0.5)
	_check(card.position == target and not mover.is_processing(), "settled cards stop updating")
	mover.move_to(Vector2(170, 622), 0.81, true, true, 2, false)
	_check(card.position.y > 622 and card.modulate.a == 0.0, "recycled card enters from below")
	card.hide()
	_check(not mover.is_processing(), "hidden cards stop updating")
	card.show()
	mover.move_to(target, 1.0, false, false, 0, false)
	_check(card.position == target and card.modulate.a == 1.0, "motion disabled snaps immediately")
	mover.move_to(target + Vector2(0, 463), 1.0, false, false, 1, false)
	var adjacent: Vector2 = card.position
	mover.move_to(target, 1.0, true, false, 0, false)
	_check(card.position == adjacent and card.modulate.a == 1.0,
		"Moving across five expanded levels keeps the adjacent card on screen")
	card.free()

func _clock() -> void:
	var bars := preload("res://pages/song_select/bars.tscn").instantiate()
	root.add_child(bars)
	var clock := bars.get_node("Header/Time")
	_check(clock._reveal == null and clock.accessibility_name.length() == 5, "First time appears immediately")
	clock.show_time(23, 59, false)
	clock.show_time(0, 0, true)
	var reveal: Tween = clock._reveal
	_check(reveal != null and clock.accessibility_name == "00:00", "Animate across midnight")
	clock.show_time(0, 0, true)
	_check(clock._reveal == reveal, "Repeated refresh preserves the current animation")
	bars.motion = false
	_check(clock._reveal == null and not reveal.is_valid(), "Motion off settles the clock")
	clock.show_time(0, 1, bars.motion)
	_check(clock._reveal == null and clock.accessibility_name == "00:01", "Instant minute with motion off")
	bars.motion = true
	clock.show_time(0, 2, bars.motion)
	bars.hide()
	_check(clock._reveal == null, "Hiding the bars stops the clock animation")
	bars.free()

func _preview() -> void:
	var bars := preload("res://pages/song_select/bars.tscn").instantiate()
	root.add_child(bars)
	bars.listed(1)
	var start := bars.get_node("Footer/Start")
	await process_frame
	await process_frame
	var animated := start.material as ShaderMaterial
	_check(animated != null and animated.get_shader_parameter("compact_size") == start.size,
			"YOKKO animates at the actual button size without hover")
	bars.pack_mode(true, "")
	await process_frame
	_check(start.caption == "select.enter_group" and start.material == null, "Browsing changes the launch label")
	bars.pack_mode(false, "")
	start.motion = false
	start._light(1.0)
	await process_frame
	_check(start.material == null, "Disabling motion stops the launch wave")
	_check(start.caption == "select.launch" and start.amount == 1.0, "Disabled motion applies hover instantly")
	start._light(0.0)
	start.motion = true
	await process_frame
	_check(start.material == animated, "Re-enabling motion reuses the launch surface")
	start.button_down.emit()
	start.button_up.emit()
	_check(start.pressure > 0 and start.pressure < 1, "same-frame tap still has a release")
	start.motion = false
	_check(start.pressure == 0, "motion off settles a short tap")
	start.motion = true
	bars.listed(0)
	await process_frame
	_check(start.material == null, "An empty list disables launch motion")
	bars.listed(1)
	var player := bars.get_node("Footer/Player")
	var preview := Preview.new()
	player.add_child(preview)
	player.bind(preview)
	player.playhead_changed.connect(func(seconds: float) -> void:
		_updates += 1
		_last = seconds
	)
	player.get_node("Seek").draw.connect(func() -> void: _wave_draws += 1)
	player.select(1, 0, 180.0)
	await process_frame
	_updates = 0
	_wave_draws = 0
	for i in 32:
		preview.seconds = (i + 1) / 160.0
		await process_frame
	_check(_updates == 32 and _last == preview.seconds, "follow every changed audio position")
	_check(_wave_draws <= 1, "unchanged waveform bars keep their draw commands")
	preview.busy = true
	preview.seconds = 0.0
	await process_frame
	_check(_updates == 32, "do not rewind during an asynchronous seek")
	preview.busy = false
	preview.seconds = 12.0
	preview.paused = true
	player._tick()
	_check(_last == 12.0 and not player.is_processing(), "sample paused position once")
	preview.paused = false
	player.select(2, 1, 180.0)
	player.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	preview.seconds = 14.0
	await process_frame
	_check(player.is_processing() and _last == 14.0, "background preview follows the clock by default")
	player.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	player.pause_on_focus_loss = true
	player.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	player._tick()
	_check(not player.is_processing(), "focus pause stops background preview polling")
	player.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	player._tick()
	_check(player.is_processing(), "foreground resumes frame polling")
	player.motion = false
	player._tick()
	_check(not player.is_processing(), "motion preference disables frame polling")
	player.motion = true
	player._tick()
	player.hide()
	_check(not player.is_processing(), "hidden preview stops frame polling")
	player.show()
	player._tick()
	player.suspend()
	_check(not player.is_processing(), "switching charts suspends old preview")
	bars.free()
