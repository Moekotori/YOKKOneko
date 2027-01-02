extends HSlider
## Keep the native slider's keyboard and pointer mapping, including the grabber inset.

enum RailStyle { ROUND, SCALE, NOTCH }
@export var rail_style := RailStyle.ROUND
@export_range(5, 80, 5) var scale_ticks := 40
@export var accent := Color("ff89ad")
@export var track_color := Color("373b54")
@export var track_active_color := Color("424663")
var _down := false

func _ready() -> void:
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(queue_redraw)
	drag_started.connect(func() -> void:
		_down = true
		queue_redraw()
	)
	drag_ended.connect(func(_moved: bool) -> void:
		_down = false
		queue_redraw()
	)
	visibility_changed.connect(func() -> void: _down = false)

func _draw() -> void:
	var inset := get_theme_icon("grabber").get_width() * 0.5
	var start := Vector2(inset, size.y * 0.5)
	var end := Vector2(size.x - inset, start.y)
	var center := start.lerp(end, ratio)
	var active := editable and (_down or get_viewport().gui_get_hovered_control() == self or has_focus(true))
	var fill := accent.lightened(0.12) if active else accent
	var radius := 2.5 if active else 2.0
	var bed := track_active_color if active else track_color
	if rail_style == RailStyle.SCALE:
		_scale(start, end, center, fill, bed, active)
		return
	if rail_style == RailStyle.NOTCH:
		_strip(start, end, center, fill, bed, active)
		return
	draw_line(start, end, bed, radius * 2, true)
	draw_circle(end, radius, bed, true, -1, true)
	draw_line(start, center, fill, radius * 2, true)
	draw_circle(start, radius, fill, true, -1, true)
	if active:
		draw_circle(center, 15 if _down else 13, Color(fill, 0.18), true, -1, true)
	draw_circle(center + Vector2.DOWN, 9, Color("07091a4d"), true, -1, true)
	draw_circle(center, 8.5 if active else 7.5, Color("fff9fd"), true, -1, true)

func _scale(start: Vector2, end: Vector2, center: Vector2, fill: Color, bed: Color, active: bool) -> void:
	# Visual subdivisions only. The Range still tracks every fine adjustment.
	for i in range(1, scale_ticks + 1):
		var at := start.lerp(end, float(i - 1) / (scale_ticks - 1))
		if absf(at.x - center.x) < 7:
			continue
		var half := 11.0 if i % 5 == 0 else 7.0
		var skew := Vector2(-half * 0.24, half)
		var color := fill if at.x < center.x else bed.lightened(0.13 if i % 5 == 0 else 0.05)
		draw_line(at - skew, at + skew, color, 5, true)
	_handle(center, 17 if active else 15, 7)

func _strip(start: Vector2, end: Vector2, center: Vector2, fill: Color, bed: Color, active: bool) -> void:
	var depth := Vector2(-0.75, 3)
	draw_colored_polygon(PackedVector2Array([start - depth, end - depth, end + depth, start + depth]), bed)
	if center.x > start.x:
		draw_colored_polygon(PackedVector2Array([start - depth, center - depth, center + depth, start + depth]), fill)
	_handle(center, 12 if active else 10, 6)

func _handle(center: Vector2, height: float, thickness: float) -> void:
	var tip := Vector2(-height * 0.24, height)
	draw_line(center - tip, center + tip, Color("19162d"), thickness + 4, true)
	draw_line(center - tip, center + tip, Color("fff8fa"), thickness, true)
