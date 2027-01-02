extends Button
## Split the play triangle along its middle so either half can become a pause bar.
const Response := preload("res://components/motion/response.gd")
const INK := Color("10202e")
@onready var _shape := Response.new(self)
@onready var _hover := Response.new(self)
@onready var _press := Response.new(self)

func _ready() -> void:
	mouse_entered.connect(_hover.move.bind(1.0, 0.12))
	mouse_exited.connect(_hover.move.bind(0.0, 0.16))
	button_down.connect(_press.press.bind(true))
	button_up.connect(_press.press.bind(false))

func show_paused(paused: bool, animate: bool) -> void:
	_shape.move(float(paused), 0.155, animate)

func _draw() -> void:
	var t := _shape.amount
	var heat := _hover.amount
	var radius := 23.0 + 1.5 * heat - 2.5 * _press.amount
	var center := size * 0.5
	if heat > 0:
		draw_circle(center, radius + 3, Color(0.18, 0.85, 1, 0.17 * heat), true, -1, true)
	draw_circle(center, radius, Color("31d8f7").lerp(Color("68ebff"), heat), true, -1, true)
	draw_set_transform(center, 0, Vector2.ONE * (radius / 23.0))
	# Keep a shared edge at rest, without a gap through the triangle.
	if t >= 1.0:
		_bar(-6, 9, 9, 0)
	else:
		_bar(-6, 8 + t, -2 + 4 * t, 8 - 3.8 * t)
		_bar(2, 8 - 3.8 * t, 6 + 3 * t, 8 * (1.0 - t))

func _bar(left: float, a: float, right: float, b: float) -> void:
	var points := PackedVector2Array([Vector2(left, -a), Vector2(right, -b)])
	if b > 0:
		points.append(Vector2(right, b))
	points.append(Vector2(left, a))
	draw_colored_polygon(points, INK)
	points.append(points[0])
	draw_polyline(points, INK, 0.8, true)
