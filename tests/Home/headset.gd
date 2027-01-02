extends SceneTree
## --headless --fixed-fps 60 --path game --script ../tests/Home/headset.gd
const Echo := preload("res://pages/home/mascot_echo.gd")
var mascot := preload("res://pages/home/mascot.tscn").instantiate()
var echo: Echo
var errors := 0
var wins := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	root.add_child(mascot)
	mascot.position = Vector2(320, 220)
	mascot.scale = Vector2.ONE * 1.2
	echo = mascot.get_node("Echo")
	echo.won.connect(func(): wins += 1)
	await process_frame
	var previous := -1
	for moving in [true, false]:
		mascot.motion = moving
		mascot.position.y = 220 if moving else 50
		await process_frame
		var seen: Array[int] = []
		for turn in 4:
			_tap(Echo.LEFT if turn % 2 == 0 else Echo.RIGHT)
			var index := _active_game()
			_check(echo.visible and not mascot.get_node("Bubble").visible, "one tap starts a game")
			_check(index != previous and not seen.has(index), "no repeats in a shuffle or at the boundary")
			seen.append(index)
			previous = index
			if index == 0:
				_check(echo.phase == Echo.Phase.SHOW, "memory begins immediately")
				mascot.cancel_interaction()
				continue
			if echo.phase != Echo.Phase.COPY:
				quit(1)
				return
			var game := echo._game
			var before := wins
			var wrong := 1
			if index == 2:
				wrong = -_more(game)
			mascot.handle_ear_key(wrong)
			_check(echo.phase == Echo.Phase.RESULT and echo._wrong, "early fish, fewer stars or outside gold")
			mascot.handle_ear_key(-wrong)
			await create_timer(1.2).timeout
			for round_number in range(1, 4):
				_check(echo._game == game and echo.phase == Echo.Phase.COPY and echo._round == round_number, "keep game on retry and advance")
				var side := 1
				match index:
					1:
						await create_timer(2.2).timeout
						side = game._side
						_check(absi(side) == 1, "fish surfaced")
					2:
						side = _more(game)
						_check(game._left.size() != game._right.size(), "distinct counts")
					3:
						for frame in 130:
							if absf(game._marker - game._center) < 12:
								break
							await process_frame
				if round_number == 1:
					_tap(Vector2(250 + 73 * side, echo.get_node("Header").position.y - 45))
				elif round_number == 2:
					_tap(Echo.LEFT if side < 0 else Echo.RIGHT)
				else:
					_check(mascot.handle_ear_key(side), "F / J accepted")
				_check(echo.phase == Echo.Phase.RESULT and not echo._wrong, "correct answer")
				await create_timer(0.95).timeout
			_check(wins == before + 1 and not echo.visible and mascot.get_node("Sprite/Crown").visible, "one crown per game")
	for turn in 4:
		_tap(Echo.LEFT)
		match _active_game():
			1:
				root.focus_exited.emit()
				await create_timer(2.2).timeout
				_check(not echo.visible and echo.get_node("Header/Games/Fishing")._side == 0, "cancel pending fish")
			3:
				await create_timer(8.2).timeout
				_check(not echo.visible and not echo.get_node("Header/Games/Aim")._travel.is_valid(), "stop idle marker")
			_:
				mascot.cancel_interaction()
	mascot.hide()
	print("Headset games: %d errors" % errors)
	quit(1 if errors else 0)

func _active_game() -> int:
	return echo._game.get_index() + 1 if echo._game else 0

func _more(game: Node) -> int:
	return -1 if game._left.size() > game._right.size() else 1

func _tap(point: Vector2) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		event.position = mascot.get_global_transform() * point
		root.push_input(event, true)

func _check(ok: bool, message: String) -> void:
	if not ok:
		errors += 1
		push_error(message)
