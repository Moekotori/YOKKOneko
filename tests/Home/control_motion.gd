extends SceneTree
## Native input stays live during motion. No device, library, account or profile is needed.
const Motion := preload("res://components/motion/preference.gd")
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		_errors += 1
		push_error(label)

func _frames(count: int) -> void:
	for i in count:
		await process_frame

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var panel := Control.new()
	root.add_child(panel)
	Motion.apply(panel, true)
	var button := Button.new()
	button.position = Vector2(120, 100)
	button.size = Vector2(192, 52)
	button.self_modulate = Color(0.76, 0.72, 0.85, 0.88)
	var rest := button.self_modulate
	panel.add_child(button)
	var rect := button.get_global_rect()
	var mouse := InputEventMouseMotion.new()
	mouse.position = rect.get_center()
	root.push_input(mouse, true)
	await _frames(3)
	_check(button.self_modulate.r > rest.r, "First hover on a native button")
	mouse.position = Vector2(640, 360)
	root.push_input(mouse, true)
	await _frames(12)
	_check(button.self_modulate == rest, "Pointer exit restores the original tint")
	button.grab_focus()
	await _frames(3)
	_check(button.self_modulate.r > rest.r and button.self_modulate.a == rest.a, "Keyboard focus warms the original colour")
	button.button_down.emit()
	await _frames(3)
	_check(button.self_modulate.r < rest.r and button.get_global_rect() == rect, "Press never moves the target")
	button.button_up.emit()
	button.hide()
	_check(button.self_modulate == rest, "Hiding a pressed button restores its own tint")
	button.show()
	var copy := button.duplicate() as Button
	panel.add_child(copy)
	copy.button_down.emit()
	copy.button_up.emit()
	_check(copy.self_modulate.r < rest.r and button.self_modulate == rest, "Duplicate has independent tap feedback")
	await _frames(12)
	_check(copy.self_modulate == rest, "Release returns to rest")
	var field := LineEdit.new()
	panel.add_child(field)
	field.grab_focus()
	await _frames(3)
	_check(field.self_modulate.r > 1, "Text field focus")
	var slider := HSlider.new()
	panel.add_child(slider)
	slider.drag_started.emit()
	await _frames(2)
	_check(slider.self_modulate.r < 1, "Slider responds without smoothing its value")
	slider.drag_ended.emit(true)
	var toggle := preload("res://pages/play/mods/switch.gd").new()
	panel.add_child(toggle)
	toggle.button_pressed = true
	toggle.sync(true)
	await _frames(5)
	var amount := toggle._amount
	toggle.button_pressed = false
	_check(amount > 0 and amount < 1 and toggle._amount == amount, "Toggle reversal continues from the current pose")
	Motion.apply(root, false)
	_check(is_zero_approx(toggle._amount) and field.self_modulate == Color.WHITE and slider.self_modulate == Color.WHITE,
		"Parent preference interrupts the entire branch")
	toggle.button_pressed = true
	_check(toggle._amount == 1, "Disabled toggle travel snaps")
	Motion.apply(root, true)
	await _frames(1)
	panel.free()
	var player := preload("res://pages/home/player.tscn").instantiate()
	root.add_child(player)
	var cover: TextureRect = player.get_node("Pick/Art/Cover")
	var last: TextureRect = player.get_node("Pick/Art/PreviousCover")
	var title: Label = player.get_node("Pick/Title")
	var original := cover.texture
	var y := title.position.y
	player.select(1, false)
	await _frames(4)
	_check(last.texture == original and title.modulate.a < 1 and title.position.y > y, "Home track change")
	var mix := last.modulate.a
	player.select(0, false)
	_check(cover.texture == original and is_equal_approx(last.modulate.a, 1.0 - mix), "Thumbnail reversal keeps the previous blend")
	Motion.apply(root, false)
	_check(last.texture == null and title.position.y == y and title.modulate.a == 1, "No old artwork retained with motion off")
	Motion.apply(root, true)
	player.select(1, false)
	await _frames(17)
	_check(last.texture == null and title.modulate.a == 1 and title.position.y == y, "Completed track change releases the thumbnail")
	player.free()
	await process_frame
	print("Control motion checks: ", _errors, " errors")
	quit(int(_errors != 0))
