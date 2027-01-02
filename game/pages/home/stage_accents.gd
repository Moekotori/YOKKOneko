extends Node2D
## One small sprite sheet in the stage's 1920 × 1080 design space.
const ATLAS := preload("res://assets/home/accents.svg")
const STAR := Rect2(0, 0, 144, 192)
const PLUS := Rect2(144, 0, 96, 96)
const STRIPE := Rect2(144, 96, 96, 96)
const TRAIL := Rect2(240, 0, 528, 192)
const ICE := Color("d1f4ff")
const BLUE := Color("a3d4ff")
const PINK := Color("ff4381")
const GOLD := Color("ffe768")
const BARS := [Color("497693"), Color("497693"), Color("497693"), Color("4ad0ed"), GOLD, PINK]

var motion := true:
	set(value):
		motion = value
		_refresh()
var _player: Control
var _playing := false
var _time := 0.0
var _beat := 0.0
var _stride := 1.0

func configure(player: Control) -> void:
	_player = player
	player.playback_changed.connect(_playback)
	visibility_changed.connect(_refresh)
	_refresh()

func _playback(active: bool) -> void:
	_playing = active
	# Follow half-time on faster charts so the stripes never flicker.
	_stride = 1.0
	while _player.track.bpm / _stride > 180.0:
		_stride *= 2.0
	_refresh()

func _refresh() -> void:
	set_process(_playing and motion and is_visible_in_tree())
	queue_redraw()

func _process(_delta: float) -> void:
	var now: float = _player.visual_seconds()
	# Uncapped menus can draw many frames between audio clock samples.
	if floori(now * 120.0) == floori(_time * 120.0):
		return
	_time = now
	_beat = _player.visual_beat(now) / _stride
	queue_redraw()

func _draw() -> void:
	var live := is_processing()
	if live:
		_streak(Vector2(1150, 511), Vector2(1920, 110), fposmod(_time + 0.3, 6.9) / 2.1, ICE)
		_streak(Vector2(854, 951), Vector2(1920, 397), fposmod(_time + 4.4, 7.6) / 2.4, Color("9cf6ff"))
		_streak(Vector2(1043, 0), Vector2(833, 1080), fposmod(_time + 2.3, 8.2) / 3.6, BLUE)

	_star(346, 126, 0.36, BLUE, 0.2)
	_star(870, 256, 0.58, BLUE, 2.8)
	_star(695, 623, 0.33, BLUE, 4.4)
	_star(168, 845, 0.37, BLUE, 1.9)
	_star(1740, 515, 0.72, ICE, 3.6)
	_star(986, 775, 0.74, ICE, 0.8)
	_star(1030, 751, 1.12, GOLD, 0.0)
	_cross(85, 84, 1.0, PINK, 0.0)
	_cross(147, 64, 0.68, Color("44c9e6"), 1.4)
	_cross(846, 483, 0.84, PINK, 3.8)
	_cross(1065, 451, 1.24, ICE, 2.6)
	_cross(1826, 836, 1.0, ICE, 4.8)
	_cross(1834, 325, 1.0, GOLD, 0.9, 0.21)
	_cross(1752, 726, 0.75, PINK, 3.2, -0.17)

	for i in BARS.size():
		var lift := 0.0
		if live:
			var phase := fposmod(_beat - 0.16 * i, 4.0)
			lift = 0.5 - 0.5 * cos(minf(phase, 1.0) * TAU)
		draw_set_transform(Vector2(654 + 20 * i, 943 - 8 * lift))
		draw_texture_rect_region(ATLAS, Rect2(-16, -16, 32, 32), STRIPE, BARS[i].lerp(ICE, lift * 0.45))

func _star(x: float, y: float, radius: float, tint: Color, delay: float) -> void:
	var turn := 0.0
	if is_processing():
		var wave := sin((_time - delay) * 1.65)
		var peak := maxf(wave, 0.0)
		radius *= 0.86 + 0.12 * wave + 0.32 * peak * peak * peak
		tint.a = 0.8 + 0.2 * wave
		turn = 0.16 * cos((_time - delay) * 1.65)
	draw_set_transform(Vector2(x, y), turn, Vector2.ONE * radius)
	draw_texture_rect_region(ATLAS, Rect2(-24, -32, 48, 64), STAR, tint)

func _cross(x: float, y: float, radius: float, tint: Color, delay: float, angle := 0.0) -> void:
	if is_processing():
		var phase := _time * 1.18 + delay
		y += 6.0 * sin(phase)
		angle += 0.29 * cos(phase)
	draw_set_transform(Vector2(x, y), angle, Vector2.ONE * radius)
	draw_texture_rect_region(ATLAS, Rect2(-16, -16, 32, 32), PLUS, tint)

func _streak(start: Vector2, end: Vector2, phase: float, tint: Color) -> void:
	if phase >= 1.0:
		return
	tint.a = 0.78 * sin(PI * phase)
	draw_set_transform(start.lerp(end, 0.14 + 0.86 * phase), (end - start).angle())
	draw_texture_rect_region(ATLAS, Rect2(-149, -32, 176, 64), TRAIL, tint)
