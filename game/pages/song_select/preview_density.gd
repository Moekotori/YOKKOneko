extends "res://pages/song_select/chart_rail.gd"
## The chart and the sample share one clock. Only the note display follows
## the pointer during a drag. The transport receives one seek on release.
signal readout_changed(value: String)
signal scrubbed(seconds: float)

const UI := preload("res://pages/song_select/palette.gd")
const SINGLE := Color("a6b1c9")
var _maximum := 1.0
var _played := 0.0
var _second := -1
var _bin := -1
var _bpm := PackedFloat32Array()
var _chords := PackedFloat32Array()

func _ready() -> void:
	super()
	preview_changed.connect(_read)
	resized.connect(_place_cursor)

func configure(profile: Dictionary, visible_seconds: float) -> void:
	cancel_scrub()
	super(profile, visible_seconds)
	_bpm = profile.get("bpm", PackedFloat32Array())
	_chords = profile.get("chords", PackedFloat32Array())
	_maximum = 1.0
	if not profile.is_empty():
		for nps: float in profile.press:
			_maximum = maxf(_maximum, nps)
	_bin = -1
	_second = -1
	_played = 0.0

func scrubbing() -> bool:
	return _drag and _hover >= 0

func tick(seconds: float) -> void:
	if duration <= 0 or data.is_empty():
		return
	_played = clampf(seconds / duration, 0, 1)
	_place_cursor()
	if _hover < 0:
		_read(_played)

func _place_cursor() -> void:
	if is_node_ready():
		$Cursor.position.x = roundf(_played * (size.x - $Cursor.size.x))

func _read(fraction: float) -> void:
	if duration <= 0 or data.is_empty():
		return
	var at := _played if fraction < 0 else fraction
	var second := int(at * duration)
	var bin := _index(at)
	if second == _second and bin == _bin:
		return
	_second = second
	_bin = bin
	var label := "%s  %.1f NPS" % [UI.clock(second), data.press[bin]]
	if bin < _bpm.size():
		label += "  %d BPM" % roundi(_bpm[bin])
	readout_changed.emit(label)

func _move(x: float, begin: bool, done: bool, selecting: bool, cancelled := false) -> void:
	var was_dragging := _drag
	super(x, begin, done, selecting, cancelled)
	if scrubbing():
		scrubbed.emit(_hover * duration)
	elif was_dragging and done and not cancelled:
		scrubbed.emit(clampf(x / maxf(1, size.x), 0, 0.999) * duration)

func cancel_scrub() -> void:
	var restore := _drag
	super()
	if restore:
		scrubbed.emit(-1.0)

func _leave() -> void:
	if not _drag and _anchor < 0:
		super()

func _draw() -> void:
	if data.is_empty() or duration <= 0:
		return
	var bottom := size.y - 7.0
	var step: float = size.x * data.duration / duration / data.press.size()
	var width := maxf(1.0, step - minf(2.0, step * 0.2))
	var scale_y := (bottom - 7.0) / _maximum
	draw_rect(Rect2(0, bottom, size.x, 1), Color("ffffff38"))
	for i: int in data.press.size():
		var x: float = i * step
		if x >= size.x:
			break
		var h: float = data.press[i] * scale_y
		if h <= 0:
			continue
		var chord := _chords[i] * scale_y if i < _chords.size() else 0.0
		var w := minf(width, size.x - x)
		draw_rect(Rect2(x, bottom - h, w, h), SINGLE)
		if chord > 0:
			draw_rect(Rect2(x, bottom - h, w, chord), UI.PINK)
	_draw_jumps()
	if selection.x >= 0:
		draw_marks(selection)
	if _hover >= 0:
		var cursor := _hover * size.x
		if _anchor >= 0:
			var start := _anchor * size.x
			draw_rect(Rect2(minf(start, cursor), 1, absf(cursor - start), size.y - 3), Color(UI.PINK, 0.25))
		draw_line(Vector2(cursor, 4), Vector2(cursor, bottom + 3), Color.WHITE, 2)
