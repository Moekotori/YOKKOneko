extends Control
## Read-only timeline. All note positions and highlights follow the audio playhead.
const UI := preload("res://pages/song_select/palette.gd")
const LIGHT_MS := 105
const NOTE := Color("fafafa")
const HOLD := Color("65666d")
const RELEASE := Color("bfc0c6")

var _lanes: Array = []
var _projection: RefCounted
var _now := 0.0
var upscroll := false:
	set(value):
		if upscroll != value:
			upscroll = value
			queue_redraw()
var window_ms := 0.0:
	set(value):
		if window_ms != value:
			window_ms = value
			queue_redraw()
var _keys := 0
var _scratch := false
var _note := UI.panel(NOTE, 2)
var _painter := preload("res://pages/song_select/PreviewNotePainter.cs").new()

func _ready() -> void:
	_painter.SetStyle(_note, HOLD, RELEASE, UI.PINK, LIGHT_MS)

func reset(keys: int, scratch: bool) -> void:
	_lanes = []
	_projection = null
	_now = 0
	_keys = keys
	_scratch = scratch
	queue_redraw()

func load_pattern(lanes: Array, projection: RefCounted = null) -> void:
	var count: int = projection.Keys if projection else lanes.size()
	if count == 0 or count == _keys:
		_lanes = lanes
		_projection = projection
		queue_redraw()

func tick(seconds: float) -> void:
	# A seek can complete before the async notes arrive, including while paused.
	_now = seconds * 1000.0
	if (_projection or not _lanes.is_empty()) and is_visible_in_tree():
		queue_redraw()

func _draw() -> void:
	if _keys <= 0:
		return
	if upscroll:
		draw_set_transform(Vector2(0, size.y), 0, Vector2(1, -1))
	var pitch := size.x / _keys
	var gap := clampf(pitch * 0.06, 3, 8)
	var thickness := clampf(size.y * 0.019, 8, 12)
	var line: float = size.y * _painter.HitFraction
	draw_rect(Rect2(0, line, size.x, 1.5), Color("ffffff78"))
	for i in _keys:
		var left := i * pitch
		var turntable := _scratch and (i == 0 or _keys >= 10 and i == _keys - 1)
		if turntable or (not _scratch and i * 2 == _keys - 1):
			draw_rect(Rect2(left, 0, pitch, size.y), Color("ffffff0b"))
		if i > 0:
			draw_rect(Rect2(left - 0.5, 0, 1, size.y), Color("ffffff20"))
		draw_rect(Rect2(left + gap * 0.5, line - 2, pitch - gap, 5), Color("ffffff38"))
	if _projection and window_ms > 0.0:
		_painter.Paint(self, _projection, _now, window_ms, gap, thickness)
		return
	if not _lanes.is_empty() and window_ms > 0.0:
		for i in _keys:
			var lane := Rect2(i * pitch + gap * 0.5, 0, pitch - gap, line)
			_notes(_lanes[i], lane, thickness)

func _notes(times: PackedInt32Array, lane: Rect2, thickness: float) -> void:
	var first := times.bsearch(floori(_now - LIGHT_MS))
	first -= first % 2
	var light := 0.0
	var scale_y := lane.size.y / window_ms
	for j in range(first, times.size(), 2):
		var head := times[j] - _now
		if head >= window_ms:
			break
		var tail := times[j + 1] - _now
		if head <= 0:
			light = clampf(1.0 + float(tail) / LIGHT_MS, 0.0, 1.0)
		if tail < 0:
			continue
		var front := lane.end.y - maxf(head, 0) * scale_y
		var back := lane.end.y - minf(tail, window_ms) * scale_y
		if front > back:
			var inset := lane.size.x * 0.115
			var body := Rect2(lane.position.x + inset, back, lane.size.x - inset * 2, front - back)
			draw_rect(body, HOLD)
			if tail < window_ms:
				draw_rect(Rect2(body.position, Vector2(body.size.x, minf(3, body.size.y))), RELEASE)
		var height := minf(thickness, front)
		draw_style_box(_note, Rect2(lane.position.x, front - height, lane.size.x, height))
	if light > 0:
		_painter.Light(self, lane.position.x, lane.end.y, lane.size.x, light)
