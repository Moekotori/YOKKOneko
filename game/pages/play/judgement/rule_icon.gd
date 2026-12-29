extends Control

enum Mark { TARGET, HOLD, MINE }
@export var mark := Mark.TARGET
const ACCENT := Color("ff93b7")

func _draw() -> void:
	var c := size * 0.5
	match mark:
		Mark.TARGET:
			draw_circle(c, 13, ACCENT, false, 2.5, true)
			draw_circle(c, 5, ACCENT, true, -1, true)
			for v in [Vector2.UP, Vector2.RIGHT, Vector2.DOWN, Vector2.LEFT]:
				draw_line(c + v * 10, c + v * 18, ACCENT, 2.5, true)
		Mark.HOLD:
			draw_line(c + Vector2(-8, -6), c + Vector2(8, -6), ACCENT, 2.4, true)
			draw_line(c + Vector2(-8, 6), c + Vector2(8, 6), ACCENT, 2.4, true)
			for side in [-1, 1]:
				var at := c + Vector2(8 * side, 0)
				var angle := PI if side < 0 else 0.0
				draw_arc(at, 6, angle - PI / 2, angle + PI / 2, 14, ACCENT, 2.4, true)
				draw_circle(at, 2, ACCENT, true, -1, true)
		Mark.MINE:
			var at := c + Vector2(-2, 3)
			draw_circle(at, 9.5, ACCENT, false, 2.4, true)
			draw_arc(at, 5, PI, 1.42 * PI, 8, ACCENT, 2, true)
			draw_line(c + Vector2(4, -4), c + Vector2(7, -8), ACCENT, 3.5, true)
			for v in [Vector2.UP, Vector2(1, -1).normalized(), Vector2.RIGHT]:
				var fuse := c + Vector2(7, -8)
				draw_line(fuse + v * 3, fuse + v * 7, ACCENT, 2, true)
