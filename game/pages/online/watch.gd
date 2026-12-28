extends Control

const UI := preload("res://pages/song_select/palette.gd")
var _data := {}
var _stamp := 0
var _last := -1

func update_frame(info: Dictionary) -> void:
	if _last == info.seq:
		return
	_last = info.seq
	_data = info
	_stamp = Time.get_ticks_msec()
	set_process(info.has("lanes"))
	queue_redraw()

func _process(_delta: float) -> void:
	queue_redraw()
	if Time.get_ticks_msec() - _stamp > 1400:
		set_process(false)

func _draw() -> void:
	var font := get_theme_default_font()
	if not _data.has("lanes"):
		draw_string(font, Vector2(0, 240), tr("live.wait"), HORIZONTAL_ALIGNMENT_CENTER, size.x, 24, UI.MUTED)
		return
	var age := minf(1400, Time.get_ticks_msec() - _stamp) - 750
	var count: int = _data.lanes
	var width := 472.0 / count
	var hit := size.y - 56
	var now: float = _data.ms + age * _data.rate
	draw_rect(Rect2(12, 0, 472, size.y), Color("0c0e1b"))
	# Rewind the snapshot to the buffered display time, keeping short taps visible.
	var held: int = _data.down
	var flash := 0
	for i in range(0, _data.hits.size() - 1, 2):
		var edge: int = _data.hits[i]
		var lane := edge if edge >= 0 else ~edge
		if lane >= count:
			continue
		var elapsed: float = _data.hits[i + 1] + age
		if elapsed < 0:
			held = held & ~(1 << lane) if edge >= 0 else held | (1 << lane)
		elif edge >= 0 and elapsed < 105:
			flash |= 1 << lane
	for lane in count:
		var x := 12 + lane * width
		draw_line(Vector2(x, 0), Vector2(x, size.y), Color("343951"))
		var lit := ((held | flash) & (1 << lane)) != 0
		draw_rect(Rect2(x + 2, hit, width - 4, 52), UI.PINK if lit else Color("343951"))
	for i in range(0, _data.notes.size() - 2, 3):
		var lane: int = _data.notes[i]
		if lane < 0 or lane >= count:
			continue
		var scale_y := hit / (1200.0 * maxf(.1, _data.rate))
		var head := hit - (float(_data.notes[i + 1]) - now) * scale_y
		var tail := hit - (float(_data.notes[i + 2]) - now) * scale_y
		if tail > hit or head < 0:
			continue
		var color := UI.LIGHT if lane % 2 == 0 else UI.PINK
		draw_rect(Rect2(15 + width * lane, maxf(0, tail - 12), width - 6, minf(hit, head) - maxf(0, tail - 12)), color)
	draw_string(font, Vector2(540, 90), _data.player, HORIZONTAL_ALIGNMENT_LEFT, size.x - 552, 29, UI.PINK)
	draw_string(font, Vector2(540, 142), _data.title, HORIZONTAL_ALIGNMENT_LEFT, size.x - 552, 21, UI.MUTED)
	draw_string(font, Vector2(540, 251), "%07d" % _data.score, HORIZONTAL_ALIGNMENT_LEFT, -1, 58)
	draw_string(font, Vector2(540, 318), "%.2f%%    %d×" % [_data.accuracy, _data.combo], HORIZONTAL_ALIGNMENT_LEFT, -1, 30)
	draw_string(font, Vector2(540, 393), "%s   /   %s" % [UI.clock(maxf(0, now) / 1000.0), UI.clock(_data.end / 1000.0)], HORIZONTAL_ALIGNMENT_LEFT, -1, 20, UI.MUTED)
	for i in range(0, _data.hits.size() - 1, 2):
		var elapsed: float = _data.hits[i + 1] + age
		if elapsed >= 0 and elapsed < 1400 and _data.hits[i] >= 0 and _data.hits[i] < count:
			draw_rect(Rect2(540 + elapsed * .27, 432 + _data.hits[i] * 14, 5, 10), UI.PINK)
