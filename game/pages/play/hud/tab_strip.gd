extends Control
## The editor owns the selection. This strip only follows its buttons.
@export var show_keys := false
@onready var _line := preload("res://components/tab_motion.gd").new(self, Vector2.ZERO)
var _active: Button

func _ready() -> void:
	_line.moved.connect(queue_redraw.unbind(1))
	resized.connect(_align.bind(false))

func select(tab: Button, motion: bool) -> void:
	_active = tab
	_align(motion)

func _align(motion: bool) -> void:
	if not _active:
		return
	var inset := 10.0 if show_keys else 14.0
	_line.move_to(Vector2(_active.position.x + inset, _active.size.x - inset * 2), motion)

func _draw() -> void:
	var accent := get_theme_color("accent", "HudEditor")
	if show_keys:
		for tab: Button in get_children():
			var tint := accent if tab == _active else Color("a6a8ae")
			_keyboard(tab.position + Vector2(30, size.y / 2), tab.get_index(), tint)
	if _line.bounds.y <= 0:
		return
	var left := Vector2(_line.bounds.x, size.y)
	var right := left + Vector2(_line.bounds.y, 0)
	var rise := Vector2(0, -size.y * 0.85)
	var lit := Color(accent, 0.11)
	var dim := Color(accent, 0)
	draw_polygon([left, right, right + rise, left + rise], [lit, lit, dim, dim])
	draw_rect(Rect2(left - Vector2(0, 2), Vector2(_line.bounds.y, 2)), accent)

func _keyboard(center: Vector2, index: int, tint: Color) -> void:
	if index == 2:
		for i in [-1, 0, 1]:
			draw_circle(center + Vector2(i * 7, 0), 2.1, tint, true, -1, true)
		return
	for key in 4:
		var x := center.x - 11 + key * 6
		draw_rect(Rect2(x, center.y + (1 if index else -7), 4, 7 if index else 14), tint)
		if index == 1 and key < 3:
			draw_rect(Rect2(x + 3, center.y - 8, 4, 7), tint)
