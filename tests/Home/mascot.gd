extends SceneTree
## Run with --headless --fixed-fps 60 --path game --script ../tests/Home/mascot.gd
const EAR := Vector2(98, 190)
const HALO := Vector2(250, 30)
const BOX := Vector2(250, 370)
const CHEEK := Vector2(210, 230)
const Echo := preload("res://pages/home/mascot_echo.gd")
var mascot := preload("res://pages/home/mascot.tscn").instantiate()
var echo: Echo
var shown: Array[int] = []
var errors := 0

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	root.add_child(mascot)
	mascot.position = Vector2(150, 180)
	mascot.scale = Vector2.ONE * 0.84
	echo = mascot.get_node("Echo")
	echo.cue.connect(func(side: int):
		if echo.phase == Echo.Phase.SHOW:
			shown.append(side))
	await process_frame

	var sprite := mascot.get_node("Sprite") as AnimatedSprite2D
	var fish := mascot.get_node("Fish") as Sprite2D
	_drag(HALO, Vector2(450, 200))
	_expect(fish.visible and sprite.rotation == 0, "preserve current pose when drag starts")
	await process_frame
	_expect(sprite.rotation > 0 and sprite.rotation < 0.11, "pass through intermediate pose")
	await create_timer(0.12).timeout
	var tilt := sprite.rotation
	_move(Vector2(450, 200), Vector2(60, 190))
	_expect(tilt > 0.108 and sprite.rotation == tilt and not fish.flip_h, "reverse without snapping")
	await create_timer(0.15).timeout
	_expect(fish.flip_h and sprite.rotation < -0.09, "turn and follow")
	_button(Vector2(60, 190), false)
	_message("miss")
	_drag(HALO, Vector2(241, 250))
	_message("bite")
	_button(Vector2(241, 250), false)
	_message("yum")
	await create_timer(0.25).timeout
	_expect(not mascot.get_node("Fish").visible, "finish bite")

	_drag(BOX, BOX + Vector2(0, 125))
	_message("release")
	await create_timer(0.14).timeout
	_expect(sprite.scale.y < 0.81, "squash before spring jump")
	_button(BOX + Vector2(0, 125), false)
	_message("orbit")
	await create_timer(0.25).timeout
	_expect(mascot.get_node("Sprite").position.y < 365, "spring jump")
	_expect(mascot.get_node("Bubble").modulate.a == 0, "clear flight path")
	await create_timer(0.9).timeout
	_expect(mascot.get_node("Sprite").position == mascot.REST, "bounce settles")
	_expect(mascot.get_node("Bubble").modulate.a == 1, "reply on landing")
	await create_timer(0.25).timeout
	_expect(not sprite.is_processing() and not fish.is_processing(), "no idle follow processing")
	for key in ["box", "again", "encore"]:
		_tap(BOX)
		_message(key)
	_drag(Vector2(190, 140), Vector2(310, 140))
	_button(Vector2(310, 140), false)
	_message("pet")
	_button(CHEEK, true)
	await create_timer(0.75).timeout
	_button(CHEEK, false)
	_message("hold")

	mascot.set_music(128, func(): return 2.85)
	_tap(EAR)
	_message("music")
	_tap(EAR)
	_tap(EAR)
	await _wait_for_copy()
	_expect(shown.size() == 3, "ignore taps during demo")
	if shown.is_empty():
		quit(1)
		return
	var first := shown.duplicate()
	_tap(_ear(-first[0]))
	_expect(echo.phase == Echo.Phase.RESULT, "wrong answer")
	shown.clear()
	await _wait_for_copy()
	_expect(shown == first, "replay same notes")
	for count in range(3, 6):
		_expect(shown.size() == count, "round length")
		var notes := shown.duplicate()
		shown.clear()
		for side in notes:
			_tap(_ear(side))
			await process_frame
		if count < 5:
			await _wait_for_copy()
			_expect(shown.slice(0, count) == notes, "extend previous pattern")
	await create_timer(1.0).timeout
	_message("win")
	_expect(mascot.get_node("Sprite/Crown").visible and not echo.visible, "crown")

	mascot.motion = false
	_expect(not sprite.is_playing() and sprite.scale == Vector2.ONE, "stop idle animation")
	mascot.set_music(0, Callable())
	mascot.position.y = 50
	await process_frame
	_expect(echo.get_node("Header").position.y > 0, "fit prompt on box when headroom is tight")
	_tap(EAR)
	_tap(EAR)
	await _wait_for_copy()
	_expect(shown.size() == 3, "silent demo with motion disabled")
	_expect(mascot.get_node("Sprite").rotation == 0, "no nod")
	_tap(CHEEK)
	_message("cheek")
	_expect(not echo.visible, "leave via another gesture")
	_drag(HALO, Vector2(400, 120))
	mascot.hide()
	_button(CHEEK, false)
	mascot.show()
	_expect(not mascot.get_node("Fish").visible, "cancel drag when hidden")
	_tap(EAR)
	_tap(EAR)
	root.focus_exited.emit()
	await create_timer(1.0).timeout
	_expect(not echo.visible and shown.size() == 3, "cancel pending cues")
	_tap(EAR)
	_tap(EAR)
	await _wait_for_copy()
	await create_timer(8.2).timeout
	_expect(not echo.visible, "dismiss unattended challenge")
	print("Home mascot: %d errors" % errors)
	quit(1 if errors else 0)

func _wait_for_copy() -> void:
	for frame in 900:
		if echo.phase == Echo.Phase.COPY:
			return
		await process_frame
	_expect(false, "demo did not reach copy phase")

func _ear(side: int) -> Vector2:
	return EAR if side < 0 else Vector2(402, 190)

func _button(point: Vector2, down: bool) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.pressed = down
	event.position = mascot.get_global_transform() * point
	root.push_input(event, true)

func _tap(point: Vector2) -> void:
	_button(point, true)
	_button(point, false)

func _drag(start: Vector2, end: Vector2) -> void:
	_button(start, true)
	_move(start, end)

func _move(start: Vector2, end: Vector2) -> void:
	var event := InputEventMouseMotion.new()
	event.button_mask = MOUSE_BUTTON_MASK_LEFT
	event.position = mascot.get_global_transform() * end
	event.relative = (end - start) * mascot.scale
	root.push_input(event, true)

func _message(key: String) -> void:
	_expect(mascot.get_node("Bubble/Text").text == "mascot." + key and mascot.get_node("Bubble").visible, key)

func _expect(ok: bool, description: String) -> void:
	if not ok:
		errors += 1
		push_error(description)
