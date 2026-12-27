extends Button
## Feedback only. Contents and activation are owned by the scene.
@export_range(1.0, 1.2) var hover_scale := 1.04
var motion := true:
	set(value):
		motion = value
		if not value:
			_reset_scale()
var _tween: Tween

func _ready() -> void:
	flat = true
	for state in ["normal", "pressed", "hover", "focus", "disabled", "hover_pressed"]:
		add_theme_stylebox_override(state, StyleBoxEmpty.new())
	resized.connect(_center_pivot)
	_center_pivot()
	for trigger in [mouse_entered, mouse_exited, button_down, button_up, focus_entered, focus_exited]:
		trigger.connect(_refresh)
	hidden.connect(_reset_scale)

func _reset_scale() -> void:
	if _tween:
		_tween.kill()
		_tween = null
	scale = Vector2.ONE

func _center_pivot() -> void:
	pivot_offset = size * 0.5

func _refresh() -> void:
	var over := is_hovered() or has_focus()
	var target := 0.95 if is_pressed() else (hover_scale if over else 1.0)
	if _tween:
		_tween.kill()
	if motion and is_visible_in_tree():
		_tween = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_tween.tween_property(self, "scale", Vector2.ONE * target, 0.068 if is_pressed() else 0.16)
	else:
		scale = Vector2.ONE
	modulate = Color(1.08, 1.08, 1.12, modulate.a) if over else Color(1, 1, 1, modulate.a)
	queue_redraw()

func _draw() -> void:
	if has_focus() and not is_hovered():
		var ring := StyleBoxFlat.new()
		ring.draw_center = false
		ring.border_color = Color("#ff5989")
		ring.set_corner_radius_all(18)
		ring.set_border_width_all(4)
		draw_style_box(ring, Rect2(Vector2.ZERO, size).grow(4))
