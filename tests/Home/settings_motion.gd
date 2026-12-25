extends SceneTree
## Small deterministic checks. No audio device, preference writes or library scan.
const Player := preload("res://pages/home/player.gd")
var _drawer: Control
var _beat := 0.0
var _plays := 0
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _open(motion := true) -> void:
	_drawer.open(0.55, false, motion, true, false, 0.68, 0.68, 0.55)

func _run() -> void:
	root.size = Vector2i(1280, 720)
	_drawer = load("res://pages/settings/drawer.tscn").instantiate()
	_drawer.hide()
	_drawer.playback_requested.connect(func(): _plays += 1)
	root.add_child(_drawer)
	_drawer.bind_menu_beat(func(): return _beat)
	await process_frame
	var panel := _drawer.get_node("Drawer") as Panel
	var entrance := panel.get_node("Entrance") as AnimationPlayer
	var art := _drawer.get_node("%Masthead") as Control
	var reel := art.get_node("Drop/Tape/Face/Left") as TextureRect
	var rail := panel.get_node("Sidebar") as Control
	for interruption in [0.0, 0.06, 0.16, 0.28, 0.41, 0.49]:
		_open()
		entrance.advance(interruption)
		var before := panel.position.x
		_drawer.close()
		_expect(absf(before - panel.position.x) < 1, "Close keeps current pose")
		if entrance.is_playing():
			entrance.advance(0.05)
			_expect(panel.position.x <= before, "Close moves toward the left")
			entrance.advance(0.30)
		_expect(not _drawer.visible and is_zero_approx(_drawer.self_modulate.a), "Dismissed")
	_open()
	entrance.advance(0.14)
	_expect(rail.global_position.x > panel.global_position.x, "The sidebar leads")
	_expect(panel.get_node("Wake").visible, "Travel colours")
	entrance.advance(0.4)
	_expect(is_zero_approx(panel.position.x) and is_zero_approx(rail.position.x), "No offset after reopening")
	_expect(not panel.get_node("Wake").visible, "No moving edge at rest")
	var hit := art.get_node("Drop/Tape") as TextureButton
	for down in [true, false]:
		var click := InputEventMouseButton.new()
		click.position = hit.get_global_transform() * (hit.size / 2)
		click.pressed = down
		click.button_index = MOUSE_BUTTON_LEFT
		root.push_input(click, true)
	_expect(_plays == 1, "The tape activates playback exactly once")
	_drawer.set_track(Player.TRACKS[0], true, PackedByteArray(), 0.1)
	_beat = 17.25
	await process_frame
	await process_frame
	var angle := reel.rotation
	_beat = 3.0
	await process_frame
	_expect(not is_equal_approx(reel.rotation, angle), "Reels follow a seek")
	_beat = 17.25
	await process_frame
	_expect(is_equal_approx(reel.rotation, angle), "Same audio position yields the same angle")
	_drawer.set_track(Player.TRACKS[0], false, PackedByteArray(), 0.1)
	_expect(not art.is_processing(), "Paused reels are idle")
	_drawer.set_track(Player.TRACKS[0], true, PackedByteArray(), 0.1)
	_drawer.get_node("%Scroll").scroll_vertical = 140
	await process_frame
	_expect(not art.is_processing(), "Collapsed header is idle")
	var header := _drawer.get_node("%Header") as Control
	var search := _drawer.get_node("%Search") as LineEdit
	var folded := header.position.y
	search.text = "music"
	search.text_changed.emit(search.text)
	_expect(header.position.y == folded, "Filter keeps the first header pose")
	for frame in 4:
		await process_frame
	_expect(header.position.y > folded and header.position.y < 0, "Filter unfolds the header")
	search.text = "music vol"
	search.text_changed.emit(search.text)
	_expect(is_equal_approx(_drawer.get_node("%Volume").modulate.a, 1.0), "A surviving result stays bright")
	for frame in 15:
		await process_frame
	_expect(is_zero_approx(header.position.y) and art.is_processing(), "Clock resumes with the header")
	_drawer.list.show_all()
	await create_timer(0.36).timeout
	_expect(_drawer.list.scroll_vertical == 140 and search.has_focus(), "Restore the exact pre-search scroll")
	_expect(header.position.y == folded and not art.is_processing(), "Header and clock follow the restored list")
	_drawer.close()
	entrance.advance(0.3)
	_open()
	entrance.advance(0.12)
	_drawer.get_node("%Motion").button_pressed = false
	_expect(not entrance.is_playing() and is_zero_approx(panel.position.x), "Motion off settles entry")
	_drawer.close()
	_expect(not _drawer.visible, "Motion off closes immediately")
	_open(false)
	_expect(not entrance.is_playing() and not art.is_processing(), "Motion off stays idle")
	_expect(is_zero_approx(panel.position.x) and is_equal_approx(_drawer.self_modulate.a, 1), "Instant open")
	await process_frame
	var cursor := _drawer.get_node("%RowCursor") as Node2D
	var mute := _drawer.get_node("%Mute") as CheckButton
	mute.grab_focus()
	_expect(is_equal_approx(cursor.modulate.a, 1.0) and absf(cursor.global_position.y - mute.global_position.y) < 8.0,
			"Motion off places the row highlight immediately")
	search.grab_focus()
	_expect(is_zero_approx(cursor.modulate.a), "Highlight leaves with keyboard focus")
	_drawer.queue_free()
	await process_frame
	print("Settings motion: %d errors" % _errors)
	quit(1 if _errors else 0)

func _expect(ok: bool, label: String) -> void:
	if not ok:
		_errors += 1
		printerr(label)
