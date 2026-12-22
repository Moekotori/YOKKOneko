extends Node2D
## Transient accents behind the original frames, driven by the current reply tween.
const COLORS := [Color("55edff"), Color("ffdf68"), Color("ff6d9e"), Color.WHITE]
var _effect := ""
var _side := 1.0
var _progress := 1.0

func play(tween: Tween, message: String, side: float) -> void:
	_effect = message
	_side = side
	tween.tween_method(animate, 0.0, 1.0, 0.85 if message == "mascot.win" else 0.65).set_trans(Tween.TRANS_LINEAR)

func animate(progress: float) -> void:
	_progress = progress
	queue_redraw()

# Draw behind the original frames so the accents peek out from the silhouette.
func _draw() -> void:
	if _progress >= 1:
		return
	if _effect == "mascot.win":
		_confetti()
	elif _effect == "mascot.orbit" or _effect == "mascot.launch":
		_launch_trails()
	for i in 3:
		var t := clampf((_progress - i * 0.1) / 0.8, 0, 1)
		var strength := sin(t * PI)
		if strength < 0.01:
			continue
		var side := _side if i != 1 else -_side
		var ink := Color("55edff") if i == 1 else Color("ffdf68")
		var center := Vector2(250 + side * (190 + 58 * t), 150 - 88 * t + i * 42)
		var radius := strength * (1.0 if i == 0 else 0.76)
		match _effect:
			"mascot.music":
				draw_set_transform(center, 0.12 + side * t * 0.35, Vector2.ONE * radius)
				for width in [11, 6]:
					var color := Color("242566") if width == 11 else ink
					draw_circle(Vector2(-6, 8), width, color, true, -1, true)
					draw_polyline(PackedVector2Array([Vector2(0, 8), Vector2(0, -20), Vector2(14, -15)]), color, width, true)
			"mascot.box", "mascot.again":
				var direction := Vector2(_side, (i - 1) * 0.55).normalized()
				var start := Vector2(250, 374) + direction * (175 + 40 * t)
				draw_line(start, start + direction * 32 * strength, Color.WHITE, 7 * strength, true)
			_:
				if _effect == "mascot.halo" or _effect == "mascot.encore":
					center = Vector2(250 + (i - 1) * (110 + t * 65), 38 - 110 * t + abs(i - 1) * 48)
				draw_set_transform(center, side * t * 0.65, Vector2.ONE * radius)
				draw_colored_polygon(PackedVector2Array([Vector2(0,-24), Vector2(5,-5), Vector2(19,0), Vector2(5,5), Vector2(0,24), Vector2(-5,5), Vector2(-19,0), Vector2(-5,-5)]), ink)
				draw_circle(Vector2.ZERO, 4, Color.WHITE)

func _confetti() -> void:
	for i in 18:
		var t := clampf((_progress - (i % 3) * 0.07) / 0.86, 0, 1)
		var side := -1 if i % 2 == 0 else 1
		var origin := Vector2(250 + side * (60 + (145 + i * 5) * t), 118 + 450 * t * t - (345 + 32 * (i % 5)) * t)
		var tip := Vector2.RIGHT.rotated(i + side * t * 9) * 8 * sin(PI * t)
		draw_line(origin - tip, origin + tip, COLORS[i % COLORS.size()], 6, true)

func _launch_trails() -> void:
	var t := minf(_progress * 1.5, 1)
	var strength := sin(t * PI)
	for i in 7:
		var foot := Vector2(145 + 35 * i, 460 - (i % 2) * 18)
		var height := (65 + 19 * (i % 3)) * strength
		draw_line(foot, foot + Vector2.UP * height, COLORS[i % COLORS.size()], 5 * strength, true)
