extends "res://pages/home/cat/challenge.gd"
## Two rows per side. Empty slots are dots, so colour is never the only clue.
const CLIPS := preload("res://assets/home/mascot/clips.svg")
const STAR := Rect2(576, 0, 288, 240)
var _left: Array[int] = []
var _right: Array[int] = []

func begin(round_number: int, _motion: bool) -> void:
	var more := randi_range(2 * round_number + 1, 2 * round_number + 3)
	var fewer := more - (2 if round_number == 1 else 1)
	var left_more := randf() < 0.5
	_left = _scatter(more if left_more else fewer)
	_right = _scatter(fewer if left_more else more)
	prompt_changed.emit("mascot.more_stars")
	queue_redraw()

func _scatter(count: int) -> Array[int]:
	var slots: Array[int] = []
	slots.assign(range(10))
	slots.shuffle()
	slots.resize(count)
	return slots

func check(side: int) -> bool:
	var correct := (_left.size() > _right.size()) == (side < 0)
	var message := "mascot.count_right" if correct else "mascot.count_wrong"
	prompt_changed.emit(tr(message) % [_left.size(), _right.size()])
	return correct

func _draw() -> void:
	draw_line(Vector2(0, -17), Vector2(0, 17), Color("dbe7f6"), 2)
	for side in [-1, 1]:
		var slots := _left if side < 0 else _right
		for i in 10:
			var center := Vector2(75 * side + (i % 5 - 2) * 26, -11 if i < 5 else 11)
			if slots.has(i):
				draw_texture_rect_region(CLIPS, Rect2(center - Vector2(15, 12.5), Vector2(30, 25)), STAR)
			else:
				draw_circle(center, 4, Color("dce8f6"), true, -1, true)
