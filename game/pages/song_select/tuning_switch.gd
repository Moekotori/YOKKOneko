extends CheckButton

const UI := preload("res://pages/song_select/palette.gd")
var _box := StyleBoxFlat.new()

func _ready() -> void:
	_box.set_corner_radius_all(4)
	_box.set_border_width_all(2)
	_box.skew = Vector2(0.18, 0)
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(queue_redraw)

func _draw() -> void:
	var center := Vector2(size.x - 26, size.y * 0.5)
	var tint := UI.PINK if button_pressed else UI.MUTED
	_box.border_color = tint.lightened(0.25) if is_hovered() else tint
	_box.bg_color = _box.border_color if button_pressed else Color.TRANSPARENT
	draw_style_box(_box, Rect2(center - Vector2(11, 11), Vector2(22, 22)))
	if button_pressed:
		UI.icon(self, "check", center, 19, UI.INK)
