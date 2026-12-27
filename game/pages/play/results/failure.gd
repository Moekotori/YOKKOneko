extends Control
## The last pulse settles into a line above the localized reason.
signal skip_requested

const PINK := Color("ff88ad")
var pulse := 0.0:
	set(value):
		pulse = value
		queue_redraw()

func present(reason: String) -> void:
	$Reason.text = reason

func _gui_input(event: InputEvent) -> void:
	if event.is_pressed() and (event is InputEventScreenTouch or
			(event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT)):
		accept_event()
		skip_requested.emit()

func _draw() -> void:
	var reach := lerpf(38.0, 170.0, ease(pulse, 0.38))
	var height := 1.0 - smoothstep(0.48, 0.95, pulse)
	var clear := Color(PINK, 0.0)
	draw_set_transform(size * 0.5 - Vector2(0, 48))
	draw_polyline_colors(PackedVector2Array([
		Vector2(-reach, 0), Vector2(-24, 0), Vector2(-14, -5 * height),
		Vector2(-8, 6 * height), Vector2(0, -21 * height), Vector2(9, 13 * height),
		Vector2(16, -4 * height), Vector2(24, 0), Vector2(reach, 0)
	]), PackedColorArray([clear, PINK, PINK, PINK, PINK, PINK, PINK, PINK, clear]), 3.0, true)
