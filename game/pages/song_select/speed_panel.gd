extends Panel
## Neko follows a drag, then settles back onto the edge without an idle loop.

const NEKO := preload("res://pages/song_select/neko.svg")
const PINK := Color("ff8bb3")
const INK := Color("171529")
const SEAM := Color("c2bbef2e")

var motion := true
var _rail: HSlider
var _peek: Tween
var _lift := 0.0:
	set(value):
		_lift = value
		queue_redraw()

func _ready() -> void:
	for rail: HSlider in [%Fine, $Playback.slider, $Od.slider]:
		rail.drag_started.connect(_start.bind(rail))
		rail.value_changed.connect(_follow)
		rail.drag_ended.connect(_release.bind(rail))
	visibility_changed.connect(_rest)

func _start(rail: HSlider) -> void:
	if motion:
		_rail = rail
		_move(1.0)

func _follow(_value: float) -> void:
	if _rail:
		queue_redraw()

func _release(_moved: bool, rail: HSlider) -> void:
	if rail == _rail:
		_move(0.0)
		_peek.tween_callback(_rest)

func _move(target: float) -> void:
	if _peek:
		_peek.kill()
	_peek = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_peek.tween_property(self, "_lift", target, 0.16)

func _rest() -> void:
	if _peek:
		_peek.kill()
		_peek = null
	_rail = null
	_lift = 0.0

func _draw() -> void:
	draw_line(Vector2(27, 129), Vector2(size.x - 27, 129), SEAM, 1.0)
	draw_line(Vector2(320, 145), Vector2(304, 215), SEAM, 1.5, true)
	var perch := Vector2(size.x - 89, 0)
	var tilt := lerpf(-0.20, 0.20, _rail.ratio) if _rail else 0.09
	draw_set_transform(perch + Vector2(0, -18 - 4 * _lift), lerpf(0.09, tilt, _lift))
	draw_texture_rect(NEKO, Rect2(-30, -25, 60, 50), false, INK)
	draw_texture_rect(NEKO, Rect2(-27, -22.5, 54, 45), false)
	draw_set_transform(perch)
	draw_rect(Rect2(-34, 0, 68, 11), INK)
	for x in [-22, 22]:
		_paw(Vector2(x, 0))
	_spark(Vector2(36, -28), 6 + _lift * 2, Color("ffdf99"))
	_spark(Vector2(44, -18), 3, Color("fff6db"))

func _paw(at: Vector2) -> void:
	draw_circle(at, 9, INK, true, -1, true)
	draw_circle(at, 7, PINK, true, -1, true)
	for x in [-2, 2]:
		draw_line(at + Vector2(x, 3), at + Vector2(x, 6), Color("dc638e"), 1.2, true)

func _spark(at: Vector2, radius: float, tint: Color) -> void:
	var points := PackedVector2Array()
	for i in 8:
		points.append(at + Vector2.UP.rotated(i * PI / 4.0) * radius * (1.0 if i % 2 == 0 else 0.36))
	draw_colored_polygon(points, tint)
