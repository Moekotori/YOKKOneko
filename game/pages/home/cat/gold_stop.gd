extends "res://pages/home/cat/challenge.gd"
## Both ears stop the marker. Reduced motion switches between discrete lights.
const INK := Color("212653")
const STEP := 21.0
var _travel: Tween
var _center := 0.0
var _radius := 0.0
var _marker := 0.0
var _smooth := true

func begin(round_number: int, motion: bool) -> void:
	_smooth = motion
	_center = randi_range(-3, 3) * STEP
	_radius = [2.5, 1.8, 1.5][round_number - 1] * STEP
	var duration := 1.8 - round_number * 0.2
	_move(-126)
	_travel = create_tween().set_loops()
	_travel.tween_method(_move, -126.0, 126.0, duration)
	_travel.tween_method(_move, 126.0, -126.0, duration)
	prompt_changed.emit("mascot.stop_gold")

func _move(value: float) -> void:
	_marker = value if _smooth else snappedf(value, STEP)
	queue_redraw()

func check(_side: int) -> bool:
	var correct := absf(_marker - _center) <= _radius
	prompt_changed.emit("mascot.bullseye" if correct else "mascot.off_target")
	return correct

func stop() -> void:
	if _travel:
		_travel.kill()

func _draw() -> void:
	var target := Vector2(_center, 0)
	var marker := Vector2(_marker, 0)
	draw_line(Vector2(-128, 0), Vector2(128, 0), Color("dce8f6"), 16)
	for side in [-1, 1]:
		draw_circle(Vector2(128 * side, 0), 8, Color("dce8f6"), true, -1, true)
		var end := target + Vector2(side * _radius, 0)
		draw_line(end + Vector2.UP * 13, end + Vector2.DOWN * 13, Color("cc7729"), 3)
	draw_line(target - Vector2(_radius, 0), target + Vector2(_radius, 0), Color("ffda59"), 22)
	for i in range(-6, 7):
		draw_circle(Vector2(STEP * i, 0), 2.4, Color.WHITE, true, -1, true)
	draw_line(marker + Vector2.UP * 18, marker + Vector2.DOWN * 18, INK, 5)
	draw_circle(marker, 11, INK, true, -1, true)
	draw_circle(marker, 8, Color("ff97b7"), true, -1, true)
	draw_circle(marker, 4, Color.WHITE, true, -1, true)
