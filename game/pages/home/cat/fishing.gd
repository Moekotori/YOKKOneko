extends "res://pages/home/cat/challenge.gd"
## Wait for the fish to appear, then choose its side.
const FISH := preload("res://assets/home/mascot/fish.svg")
const YARN := preload("res://assets/home/mascot/yarn.svg")
var _side := 0
var _reveal: Tween
var _appeared := 0

func begin(_round_number: int, _motion: bool) -> void:
	_side = 0
	prompt_changed.emit("mascot.wait_fish")
	queue_redraw()
	_reveal = create_tween()
	_reveal.tween_interval(randf_range(0.85, 2.1))
	_reveal.tween_callback(_surface)

func _surface() -> void:
	_side = [-1, 1].pick_random()
	_appeared = Time.get_ticks_msec()
	prompt_changed.emit("mascot.catch_fish")
	queue_redraw()

func check(side: int) -> bool:
	if _side == 0:
		prompt_changed.emit("mascot.early")
	elif side != _side:
		prompt_changed.emit("mascot.wrong_side")
	else:
		prompt_changed.emit(tr("mascot.caught") % (Time.get_ticks_msec() - _appeared))
	return side == _side

func stop() -> void:
	if _reveal:
		_reveal.kill()

func _draw() -> void:
	for side in [-1, 1]:
		var center := Vector2(73 * side, 0)
		draw_line(center - Vector2(47, 0), center + Vector2(47, 0), Color("d8eef9"), 4)
		if _side == 0:
			for x in [-18, 0, 18]:
				draw_circle(center + Vector2(x, 0), 5, Color("7da9d0"), true, -1, true)
		elif side == _side:
			draw_texture_rect(FISH, Rect2(center - Vector2(36, 24), Vector2(72, 48)), false)
		else:
			draw_texture_rect(YARN, Rect2(center - Vector2(23, 23), Vector2(46, 46)), false)
