extends Control
## Line icons share the button's tint and a 24-unit grid.
const UI := preload("res://pages/song_select/palette.gd")
@export var glyph := "":
	set(value):
		glyph = value
		queue_redraw()
const WHITE := Color.WHITE

func _stroke(points: PackedVector2Array, width := 1.9) -> void:
	draw_polyline(points, WHITE, width, true)

func _draw() -> void:
	draw_set_transform(size / 2.0, 0, Vector2.ONE * minf(size.x, size.y) / 24.0)
	match glyph:
		"layout":
			draw_rect(Rect2(-10, -9, 8, 11), get_theme_color("accent", "HudEditor"))
			draw_rect(Rect2(1, -9, 9, 5), get_theme_color("halo", "HudEditor"))
			draw_rect(Rect2(-10, 5, 8, 4), Color("5071e9"))
			draw_rect(Rect2(1, -1, 9, 10), WHITE)
		"layers":
			_stroke([Vector2(0,-9), Vector2(10,-4), Vector2(0,1), Vector2(-10,-4), Vector2(0,-9)], 1.6)
			for y in [0, 4]:
				_stroke([Vector2(-10,y), Vector2(0,y+5), Vector2(10,y)], 1.6)
		"info":
			draw_circle(Vector2.ZERO, 9, WHITE, false, 1.6, true)
			draw_circle(Vector2(0,-4), 1.2, WHITE, true, -1, true)
			draw_line(Vector2(0,-1), Vector2(0,5), WHITE, 2, true)
		"transfer":
			_stroke([Vector2(-9,-4), Vector2(9,-4), Vector2(4,-9)])
			_stroke([Vector2(9,4), Vector2(-9,4), Vector2(-4,9)])
		"arrow":
			_stroke([Vector2(-10,0), Vector2(9,0)])
			_stroke([Vector2(3,-6), Vector2(9,0), Vector2(3,6)])
		"copy":
			_stroke([Vector2(-7,4), Vector2(-9,4), Vector2(-9,-9), Vector2(4,-9), Vector2(4,-7)])
			draw_rect(Rect2(-4,-4,13,13), WHITE, false, 1.9, true)
		"down":
			_stroke([Vector2(-7,-3), Vector2(0,4), Vector2(7,-3)], 2.2)
		"eye", "hidden":
			_stroke([Vector2(-10,0), Vector2(-7,-3.5), Vector2(-4,-5.5), Vector2(0,-6.5),
				Vector2(4,-5.5), Vector2(7,-3.5), Vector2(10,0), Vector2(7,3.5), Vector2(4,5.5),
				Vector2(0,6.5), Vector2(-4,5.5), Vector2(-7,3.5), Vector2(-10,0)], 1.65)
			draw_circle(Vector2.ZERO, 3.2, WHITE, true, -1, true)
			if glyph == "hidden":
				draw_line(Vector2(-9,-9), Vector2(9,9), WHITE, 2.2, true)
		"undo", "redo":
			if glyph == "redo":
				draw_set_transform(size / 2.0, 0, Vector2(-1,1) * size.x / 24.0)
			_stroke([Vector2(-3,-9), Vector2(-9,-3), Vector2(-3,3)])
			_stroke([Vector2(-9,-3), Vector2(3,-3)])
			draw_arc(Vector2(3,2.5), 5.5, -PI/2, PI/2, 20, WHITE, 1.9, true)
			draw_line(Vector2(3,8), Vector2(-5,8), WHITE, 1.9, true)
		"PlayArea":
			for x in [-9, -3, 3, 9]:
				draw_line(Vector2(x, -9), Vector2(x, 9), WHITE, 1.5, true)
			draw_line(Vector2(-10, 6), Vector2(10, 6), WHITE, 2, true)
			draw_rect(Rect2(-9, -5, 6, 3), WHITE)
			draw_rect(Rect2(-3, 0, 6, 3), WHITE)
			draw_rect(Rect2(3, -8, 6, 5), WHITE)
		"trash":
			draw_line(Vector2(-9,-6), Vector2(9,-6), WHITE, 2, true)
			_stroke([Vector2(-7,-4), Vector2(-6,9), Vector2(6,9), Vector2(7,-4)])
			_stroke([Vector2(-3,-6), Vector2(-3,-9), Vector2(3,-9), Vector2(3,-6)])
			for x in [-2,2]:
				draw_line(Vector2(x,-2), Vector2(x,6), WHITE, 1.7, true)
		"PP":
			_stroke([Vector2(0,-10), Vector2(3,-3), Vector2(10,0), Vector2(3,3), Vector2(0,10),
				Vector2(-3,3), Vector2(-10,0), Vector2(-3,-3), Vector2(0,-10)])
		"UR":
			draw_line(Vector2(-10,7), Vector2(10,7), WHITE, 1.7, true)
			_stroke([Vector2(-10,4), Vector2(-7,2), Vector2(-4,-5), Vector2(-2,-8), Vector2(0,-9),
				Vector2(2,-8), Vector2(4,-5), Vector2(7,2), Vector2(10,4)])
		"CPS":
			draw_arc(Vector2(0,1), 9, PI * .81, PI * 2.19, 24, WHITE, 2.0, true)
			draw_line(Vector2(0,2), Vector2(5,-4), WHITE, 2.2, true)
			draw_circle(Vector2(0,2), 2, WHITE)
		"DanMeter":
			_stroke([Vector2(-9,4), Vector2(-3,-5), Vector2(2,2), Vector2(8,-8)])
			_stroke([Vector2(2,-8), Vector2(8,-8), Vector2(9,-2)])
			draw_line(Vector2(-9,8), Vector2(9,8), WHITE, 2)
		"Target":
			draw_circle(Vector2.ZERO, 9, WHITE, false, 1.7, true)
			draw_circle(Vector2.ZERO, 4, WHITE, false, 1.7, true)
			draw_line(Vector2.ZERO, Vector2(9,-9), WHITE, 1.8, true)
		"Curve":
			_stroke([Vector2(-10,6), Vector2(-5,-2), Vector2(-1,3), Vector2(4,-8), Vector2(10,6)])
			draw_line(Vector2(-10,9), Vector2(10,9), WHITE, 1.7, true)
		"Bias":
			draw_line(Vector2(-10,0), Vector2(10,0), WHITE, 1.7)
			for i in 5:
				draw_line(Vector2(-8 + 4*i,0), Vector2(-8 + 4*i, [6,3,-4,5,-8][i]), WHITE, 2.3)
		"Load":
			for i in 4:
				var x := -8 + 5*i
				draw_line(Vector2(x,9), Vector2(x,[2,-6,-2,1][i]), WHITE, 3)
				draw_line(Vector2(x - 1.5,-10), Vector2(x + 1.5,-10), WHITE, 2)
		"Run":
			draw_circle(Vector2(0,1), 8, WHITE, false, 1.8, true)
			draw_line(Vector2(-4,-10), Vector2(4,-10), WHITE, 2)
			draw_line(Vector2(0,1), Vector2(4,-3), WHITE, 2, true)
		"Flow":
			for i in 4:
				var x := -9 + i * 5
				draw_rect(Rect2(x, [0,-7,-2,-10][i], 3, [5,10,5,8][i]), WHITE)
				draw_rect(Rect2(x,7,3,2), WHITE)
		"Text":
			_stroke([Vector2(-8,-5), Vector2(-8,-8), Vector2(8,-8), Vector2(8,-5)])
			draw_line(Vector2(0,-8), Vector2(0,8), WHITE, 2.3, true)
			draw_line(Vector2(-4,8), Vector2(4,8), WHITE, 2.0, true)
		"Image":
			draw_rect(Rect2(-9,-8,18,16), WHITE, false, 1.8, true)
			draw_circle(Vector2(4,-3), 2, WHITE, true, -1, true)
			_stroke([Vector2(-9,4), Vector2(-4,-1), Vector2(1,4), Vector2(4,1), Vector2(9,6)], 1.7)
		"Bpm":
			_stroke([Vector2(-11,0), Vector2(-6,0), Vector2(-3,-8), Vector2(1,8), Vector2(5,-3), Vector2(7,0), Vector2(11,0)])
		"Rate":
			for x in [-7, 1]:
				_stroke([Vector2(x,-7), Vector2(x + 7,0), Vector2(x,7)], 2.3)
		"Remaining":
			_stroke([Vector2(-7,-8), Vector2(7,-8), Vector2(7,-5), Vector2(-7,5), Vector2(-7,8),
				Vector2(7,8), Vector2(7,5), Vector2(-7,-5), Vector2(-7,-8)], 1.65)
		"MaxCombo":
			_stroke([Vector2(-9,-5), Vector2(-5,0), Vector2(0,-7), Vector2(5,0), Vector2(9,-5),
				Vector2(7,6), Vector2(-7,6), Vector2(-9,-5)], 1.8)
		"Misses":
			draw_circle(Vector2.ZERO, 8.75, WHITE, false, 1.8, true)
			_stroke([Vector2(-3.3,-3.3), Vector2(3.3,3.3)])
			_stroke([Vector2(3.3,-3.3), Vector2(-3.3,3.3)])
		"Percent":
			draw_arc(Vector2.ZERO, 8.8, -PI / 2, PI * 0.95, 24, WHITE, 2.9, true)
			draw_arc(Vector2.ZERO, 8.8, PI * 0.95, PI * 1.5, 12, Color(WHITE, .32), 2.9, true)
		"Keys":
			draw_rect(Rect2(-10,-6.5,20,13), WHITE, false, 1.7, true)
			for x in [-6, -2, 2, 6]:
				draw_rect(Rect2(x - 1,-3.5,2,2), WHITE)
			draw_line(Vector2(-6,2.5), Vector2(6,2.5), WHITE, 2, true)
		"Progress":
			draw_rect(Rect2(-10,-2,20,5), WHITE, false, 1.7, true)
			draw_rect(Rect2(-10,-2,12,5), WHITE)
		"HitError":
			draw_line(Vector2(-10,0), Vector2(10,0), WHITE, 2, true)
			draw_line(Vector2(0,-7), Vector2(0,7), WHITE, 2, true)
			draw_line(Vector2(-5,-5), Vector2(-5,0), WHITE, 1.6, true)
			draw_line(Vector2(6,0), Vector2(6,5), WHITE, 1.6, true)
		"Grades":
			for i in 3:
				draw_line(Vector2(-6 + i * 6,8), Vector2(-6 + i * 6,1 - 5 * i), WHITE, 3.6, true)
		"Score", "Accuracy", "Combo", "Ceiling", "Difference":
			var mark: String = {"Score": "#", "Accuracy": "%", "Combo": "×", "Ceiling": "↑", "Difference": "±"}[glyph]
			var font := get_theme_font("font", "GroupTitle")
			draw_string(font, Vector2(-13,7.3), mark, HORIZONTAL_ALIGNMENT_CENTER, 26, 21, WHITE)
		_:
			var icon: String = {"Rating": "star", "Track": "note", "Clock": "clock", "Health": "heart"}.get(glyph, glyph)
			draw_set_transform(Vector2.ZERO)
			UI.icon(self, icon, size * 0.5, size.x)
