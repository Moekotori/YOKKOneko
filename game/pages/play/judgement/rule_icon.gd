extends Control

enum Mark { TARGET, HOLD, MINE, NO_PAUSE }
@export var mark := Mark.TARGET
const ACCENT := Color("c4c8cd")

func _draw() -> void:
	var c := size * 0.5
	draw_set_transform(c, 0, Vector2.ONE * 0.79)
	c = Vector2.ZERO
	match mark:
		Mark.TARGET:
			draw_circle(c, 13, ACCENT, false, 2.0, true)
			draw_circle(c, 4, ACCENT, true, -1, true)
			for v in [Vector2.UP, Vector2.RIGHT, Vector2.DOWN, Vector2.LEFT]:
				draw_line(c + v * 10, c + v * 18, ACCENT, 2.0, true)
		Mark.HOLD:
			draw_line(c + Vector2(-8, -6), c + Vector2(8, -6), ACCENT, 2.0, true)
			draw_line(c + Vector2(-8, 6), c + Vector2(8, 6), ACCENT, 2.0, true)
			for side in [-1, 1]:
				var at := c + Vector2(8 * side, 0)
				var angle := PI if side < 0 else 0.0
				draw_arc(at, 6, angle - PI / 2, angle + PI / 2, 14, ACCENT, 2.0, true)
				draw_circle(at, 2, ACCENT, true, -1, true)
		Mark.NO_PAUSE:
			for x in [-5, 5]:
				draw_line(Vector2(x, -10), Vector2(x, 10), ACCENT, 3, true)
			draw_line(Vector2(-13, -13), Vector2(13, 13), ACCENT, 2.5, true)
		Mark.MINE:
			var at := c + Vector2(-2, 3)
			draw_circle(at, 9.5, ACCENT, false, 2.0, true)
			draw_arc(at, 5, PI, 1.42 * PI, 8, ACCENT, 2, true)
			draw_line(c + Vector2(4, -4), c + Vector2(7, -8), ACCENT, 3.5, true)
			for v in [Vector2.UP, Vector2(1, -1).normalized(), Vector2.RIGHT]:
				var fuse := c + Vector2(7, -8)
				draw_line(fuse + v * 3, fuse + v * 7, ACCENT, 2, true)
