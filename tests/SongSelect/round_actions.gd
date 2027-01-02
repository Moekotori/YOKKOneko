extends SceneTree
## Exercise the real result controls and hold timer without opening a chart or audio device.
var _errors := 0
var _actions: Array[String] = []

func _initialize() -> void:
	_run.call_deferred()

func _check(value: bool, label: String) -> void:
	if not value:
		push_error(label)
		_errors += 1

func _key(code: Key, ctrl := false, down := true) -> InputEventKey:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.ctrl_pressed = ctrl
	event.pressed = down
	return event

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var card := preload("res://pages/play/result_card.tscn").instantiate()
	var quick := preload("res://pages/play/quick_actions.tscn").instantiate()
	for widget: Control in [card, quick]:
		root.add_child(widget)
		widget.retry_requested.connect(func() -> void: _actions.append("retry"))
	card.analysis_requested.connect(func() -> void: _actions.append("report"))
	card.leave_requested.connect(func() -> void: _actions.append("leave"))
	quick.exit_requested.connect(func() -> void: _actions.append("leave"))
	var result := {"failure": "SuddenDeath", "score": 200, "grades": [], "accuracy": 87.5, "combo": 12,
		"star_system": "Mania", "stars": 4.0, "judgement": "Test", "judgement_key": "", "fingerprint": "",
		"practice": false, "score_warning": "", "warning": "", "mods": ""}
	card.present(result, false, "")
	_check(card.failed and card.get_node("Continue").text == "play.again", "failure shows only the retry action")
	card.navigate(_key(KEY_DOWN))
	card.navigate(_key(KEY_KP_ENTER))
	card.navigate(_key(KEY_UP))
	card.navigate(_key(KEY_SPACE))
	_check(_actions == ["retry", "leave"], "failure selects retry first and wraps to leave")
	_actions.clear()
	var chord := _key(KEY_QUOTELEFT, true)
	quick.handle(chord, KEY_F9, not card.failed)
	_check(quick.visible and _actions.is_empty(), "failed play requires a hold to leave")
	root.push_input(_key(KEY_CTRL, false, false), true)
	_check(not quick.visible and not quick.is_processing(), "releasing Ctrl cancels the hold")
	var echo := _key(KEY_QUOTELEFT)
	echo.echo = true
	_check(not quick.handle(echo, KEY_QUOTELEFT, false), "repeat cannot start a fresh retry")
	_check(not quick.handle(_key(KEY_QUOTELEFT), KEY_F9, false), "rebound key replaces default")
	quick.handle(_key(KEY_F9), KEY_F9, false)
	await create_timer(.24).timeout
	_check(_actions == ["retry"] and not quick.visible, "one confirmed retry for a held custom key")
	_actions.clear()
	var touch := InputEventScreenTouch.new()
	touch.index = 1
	touch.pressed = true
	quick.hold_exit(touch)
	var drag := InputEventScreenDrag.new()
	drag.index = 1
	drag.position = Vector2(200, 180)
	root.push_input(drag, true)
	_check(not quick.visible and _actions.is_empty(), "dragging the original finger away cancels exit")
	quick.hold_exit(_key(KEY_ESCAPE))
	_check(quick.get_node("Hold").wait_time == 0.5, "Escape requires a 0.5 second hold")
	root.push_input(_key(KEY_ESCAPE, false, false), true)
	_check(not quick.visible and _actions.is_empty(), "releasing Escape early cancels exit")
	var mouse := InputEventMouseButton.new()
	mouse.pressed = true
	mouse.button_index = MOUSE_BUTTON_MIDDLE
	quick.hold_exit(mouse)
	await create_timer(.24).timeout
	_check(_actions.is_empty() and quick.visible, "no-pause exit requires the longer hold")
	await create_timer(.31).timeout
	_check(_actions == ["leave"], "held no-pause exit")
	_actions.clear()
	card.hide()
	card.show()
	result.failure = "None"
	card.present(result, false, "")
	card.navigate(_key(KEY_SPACE))
	_check(_actions == ["report"], "fresh result defaults to statistics")
	_actions.clear()
	for pressed in [true, false]:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = pressed
		click.position = card.get_node("Score").get_global_rect().get_center()
		root.push_input(click, true)
	_check(_actions == ["report"], "score opens the report once")
	quick.handle(chord, KEY_F9, not card.failed)
	_check(_actions == ["report", "leave"] and not quick.visible, "ordinary result exits immediately")
	card.present(result, true, "")
	var button: Button = card.get_node("Continue")
	var width := button.size.x - button.get_theme_stylebox("normal").get_minimum_size().x
	var measured := button.get_theme_font("font").get_string_size(button.tr(button.text),
		HORIZONTAL_ALIGNMENT_LEFT, -1, button.get_theme_font_size("font_size"))
	_check(button.text == "play.rewatch" and button.tooltip_text.is_empty() and measured.x <= width,
		"replay action fits without a shortcut hint")
	card.present({}, false, "error")
	_check(not card.get_node("Inspect").visible and not card.get_node("Continue").visible, "no stale result actions on error")
	print("Round actions: ", _errors, " errors")
	quit(1 if _errors else 0)
