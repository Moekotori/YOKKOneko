extends SceneTree
## Run with --headless --fixed-fps 60 --path game --script ../tests/Home/cat_toys.gd
var mascot := preload("res://pages/home/mascot.tscn").instantiate()
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	root.add_child(mascot)
	mascot.position = Vector2(330, 220)
	mascot.scale = Vector2.ONE * 1.35
	var cat := mascot.get_node("Sprite/BoxCat") as AnimatedSprite2D
	var clip := cat.get_node("Clip") as Sprite2D
	var paw := cat.get_node("Paws/Pad") as Sprite2D
	var tail := cat.get_node("Tail") as Sprite2D
	var yarn := mascot.get_node("Yarn")
	var ball := yarn.get_node("Ball") as Sprite2D
	var stamp := cat.get_node("Stamp") as Sprite2D
	await process_frame

	for i in 4:
		_tap(Vector2(316, 161))
		_check(clip.frame == (i + 1) % 4, "cycle all four hair clips")
	_tap(Vector2(316, 161))
	for left in [true, false]:
		_tap(Vector2(183, 299) if left else Vector2(269, 301))
		await create_timer(0.3).timeout
		_check(paw.visible and cat.get_node("Paws/Left").visible != left and cat.get_node("Paws/Right").visible == left, "lift just the chosen paw")
		_tap(Vector2(146, 265) if left else Vector2(320, 273))
		_check(cat.animation == &"happy", "high five")
		await create_timer(0.35).timeout
		_check(not paw.visible and cat.get_node("Paws/Left").visible and cat.get_node("Paws/Right").visible, "return paws to rim")

	_button(Vector2(351, 279), true)
	var drag := InputEventMouseMotion.new()
	drag.button_mask = MOUSE_BUTTON_MASK_LEFT
	drag.position = mascot.get_global_transform() * Vector2(465, 271)
	root.push_input(drag, true)
	_check(tail.rotation > 0.3, "drag tail outside portrait")
	_button(Vector2(465, 271), false)
	_check(cat.animation == &"tease", "tail release")
	await create_timer(0.82).timeout
	_check(is_zero_approx(tail.rotation), "tail settles")

	for moving in [true, false]:
		mascot.motion = moving
		_tap(Vector2(272, 432))
		for i in 5:
			if moving:
				await create_timer(0.51).timeout
			_check(yarn.visible, "ball remains playable until the fifth catch")
			_tap(ball.position)
		_check(not yarn.visible and stamp.frame == 1 and cat.animation == &"stars", "five catches award a gold stamp")
		_tap(Vector2(272, 432))
		mascot.tap_ear(-1)
		_check(not yarn.visible and mascot.get_node("Echo").visible, "ear game interrupts rally")
		mascot.cancel_interaction()

	_tap(Vector2(183, 299))
	_tap(Vector2(146, 265))
	_check(cat.animation == &"happy" and not paw.visible, "high five without motion")
	_tap(Vector2(272, 432))
	yarn.get_node("Timeout").start(0.05)
	await create_timer(0.1).timeout
	_check(not yarn.visible, "idle rally closes")
	mascot.motion = true
	_tap(Vector2(272, 432))
	root.focus_exited.emit()
	_check(not yarn.visible and yarn.get_node("Timeout").is_stopped(), "focus loss clears rally")
	_tap(Vector2(269, 301))
	mascot.hide()
	await create_timer(0.4).timeout
	_check(not paw.visible and not cat.is_playing() and cat.get_node("Expression").is_stopped(), "hide clears feedback")
	mascot.show()
	_check(clip.frame == 1 and stamp.frame == 1, "keep accessories during this visit")
	_check(not cat.is_playing() and cat.frame == 0, "showing the cat does not animate it")
	print("Box cat toys: %d errors" % errors)
	quit(1 if errors else 0)

func _button(point: Vector2, down: bool) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.pressed = down
	event.position = mascot.get_global_transform() * point
	root.push_input(event, true)

func _tap(point: Vector2) -> void:
	_button(point, true)
	_button(point, false)

func _check(ok: bool, message: String) -> void:
	if not ok:
		errors += 1
		push_error(message)
