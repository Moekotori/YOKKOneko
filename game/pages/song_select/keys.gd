extends Control
## Read-only timeline. Position is always supplied by the preview audio clock.
const UI := preload("res://pages/song_select/palette.gd")
var _names := {}
const WINDOW_MS := 1450.0
const LANE_HEIGHT := 145.0
var _lanes: Array = []
var _keys := 4
var _scratch := false
var _now := 0
var _enabled := true
var has_audio := false
var _key := UI.panel(Color("171a3270"), 10, Color("c8d7ff51"))
var _lights := [Color("80e8f4"), UI.PINK, Color("fede82")]
var _caps: Array[StyleBoxFlat] = []
var _strips: Array[StyleBoxFlat] = []
var _sweep: GradientTexture2D
var _entry: Tween
var _static := true

func _ready() -> void:
	for color: Color in _lights:
		_caps.append(UI.panel(color, 10, Color.TRANSPARENT, 0, Color(color, 0.48), 9))
		_strips.append(UI.panel(color, 3))
	_sweep = GradientTexture2D.new()
	_sweep.gradient = Gradient.new()
	_sweep.gradient.colors = PackedColorArray([Color("20254400"), Color("12152f91")])
	_sweep.fill_from = Vector2.ZERO
	_sweep.fill_to = Vector2.DOWN

func bind_keys(profile: RefCounted) -> void:
	for count in profile.WIDTHS:
		_names[count] = Array(profile.lanes(count)).map(profile.caption)
	queue_redraw()

func reset(keys: int, scratch := false) -> void:
	_keys = keys
	_scratch = scratch
	_lanes = []
	_now = 0
	_static = true
	position.y = 107.0
	if _entry:
		_entry.kill()
	queue_redraw()

func enable(enabled: bool) -> void:
	_enabled = enabled
	queue_redraw()

func load_pattern(lanes: Array) -> void:
	if lanes.size() != _keys:
		return
	_lanes = lanes
	if _static and _enabled:
		_static = false
		if _entry:
			_entry.kill()
		_entry = create_tween().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_entry.tween_property(self, "position:y", 107.0, 0.34).from(98.0)
	queue_redraw()

func tick(seconds: float) -> void:
	if not _lanes.is_empty() and is_visible_in_tree() and _enabled:
		_now = roundi(seconds * 1000)
		queue_redraw()

func _draw() -> void:
	var font := get_theme_font("strong", "Song")
	var names: Array = _names.get(_keys, [])
	if names.is_empty():
		return
	var x := 0.0
	var live := _enabled and has_audio
	var y := LANE_HEIGHT + 6.0 if live else 0.0
	var gap := 4.0 if _keys >= 9 else 8.0
	for i in _keys:
		var lane_w := 84.0 if names[i] == "SPACE" else (69.0 if _keys == 4 else 51.0)
		var tone := 2 if names[i] == "SPACE" else (0 if i == 0 or i == _keys - 1 else 1)
		if _scratch or _keys >= 9:
			lane_w = (450.0 + gap) / _keys - gap
			tone = 1 if _scratch and (i == 0 or _keys >= 10 and i == _keys - 1) else (2 if names[i] == "SPACE" else 0)
		var box := Rect2(x, y, lane_w, 40)
		var lit := false
		if live:
			draw_texture_rect(_sweep, Rect2(x, 0, lane_w, LANE_HEIGHT), false)
			draw_rect(Rect2(x, LANE_HEIGHT - 2, lane_w, 2), Color(_lights[tone], 0.55))
			if not _lanes.is_empty():
				lit = _notes(_lanes[i], x, lane_w, tone)
		draw_style_box(_caps[tone] if lit else _key, box)
		var label: String = "SPC" if names[i] == "SPACE" and lane_w < 56 else names[i]
		if _scratch and tone == 1:
			draw_rect(Rect2(x + 5, y + 35, lane_w - 10, 2), UI.PINK)
		draw_string(font, Vector2(x, y + 26), label, HORIZONTAL_ALIGNMENT_CENTER, lane_w, 17 if label.length() <= 4 else 11, UI.INK if lit else UI.LIGHT)
		x += lane_w + gap

func _notes(times: PackedInt32Array, x: float, width: float, tone: int) -> bool:
	var color: Color = _lights[tone]
	var first := times.bsearch(_now - 105)
	first -= first % 2
	var lit := false
	for j in range(first, times.size(), 2):
		var head := times[j] - _now
		if head > WINDOW_MS:
			break
		var tail := times[j + 1] - _now
		if head <= 0 and tail >= -105:
			lit = true
		if tail < 0:
			continue
		var front := clampf(1.0 - head / WINDOW_MS, 0, 1)
		var back := clampf(1.0 - tail / WINDOW_MS, 0, 1)
		if front > back:
			draw_rect(Rect2(x + 6, back * LANE_HEIGHT, width - 12, (front - back) * LANE_HEIGHT), Color(color, 0.33))
		if front > 0.22:
			draw_style_box(_strips[tone], Rect2(x + 4, front * (LANE_HEIGHT - 7), width - 8, 7))
		else:
			draw_rect(Rect2(x + 4, front * (LANE_HEIGHT - 7), width - 8, 7), Color(color, front / 0.22))
	return lit
