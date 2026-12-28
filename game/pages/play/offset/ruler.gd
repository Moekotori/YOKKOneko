extends HSlider
## Pointer mapping and keyboard accessibility are provided by the native slider.
## Zoom around the selected value without moving the scale underneath a drag.

const UI := preload("res://pages/song_select/palette.gd")
const EARLY := Color("84caff")
const LATE := UI.PINK
const NEUTRAL := Color("f5f5ff")
const ACCENT := Color("ffda75")
const DIGITS := preload("res://themes/fonts/bold.tres")
const FINE_SPAN := 200
const DIVISIONS := 40
var _down := false
var _active := false

static func tone(ms: int) -> Color:
	return EARLY if ms < 0 else (LATE if ms > 0 else NEUTRAL)

func _ready() -> void:
	drag_started.connect(func() -> void:
		_down = true
		queue_redraw()
	)
	drag_ended.connect(func(_moved: bool) -> void:
		_down = false
		queue_redraw()
	)
	visibility_changed.connect(func() -> void: _down = false)
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(queue_redraw)

func frame(ms: int, limits: Array, wide: bool) -> void:
	var low: int = limits[0]
	var high: int = limits[1]
	if not wide:
		var mid := 0 if absi(ms) <= 100 else snappedi(ms, 50)
		low = clampi(mid - 100, low, high - FINE_SPAN)
		high = low + FINE_SPAN
	set_block_signals(true)
	min_value = minf(low, min_value)
	max_value = high
	min_value = low
	value = ms
	set_block_signals(false)
	queue_redraw()

func highlight(active: bool) -> void:
	_active = active
	queue_redraw()

func _draw() -> void:
	var inset := get_theme_icon("grabber").get_width() * 0.5
	var span := size.x - inset * 2
	var y := 30.0
	var x := inset + span * ratio
	var zero := inset + span * clampf(-min_value / (max_value - min_value), 0.0, 1.0)
	var hot := _down or get_viewport().gui_get_hovered_control() == self
	var ink := ACCENT if _active else Color("b7abb4")
	var line := Color("746773") if hot else Color("544b54")
	draw_line(Vector2(inset, y), Vector2(size.x - inset, y), line, 4)
	if x != zero:
		draw_line(Vector2(zero, y), Vector2(x, y), ink, 4)
	for i in range(0, DIVISIONS + 1, 1 if _active or hot else 5):
		var t := float(i) / DIVISIONS
		var at := inset + span * t
		var tick := roundi(lerpf(min_value, max_value, t))
		var major := i % 10 == 0
		var length := 12 if major else (7 if i % 5 == 0 else 3)
		draw_line(Vector2(at, y - length - 1), Vector2(at, y - 1), ink if tick == 0 else line, 1.6, true)
		if major:
			var caption := "%+d" % tick if tick else "0"
			draw_string(DIGITS, Vector2(at - 32, y + 26), caption, HORIZONTAL_ALIGNMENT_CENTER,
					64, 15, Color("c5b9c0") if _active else Color("958993"))
	draw_circle(Vector2(x, y), 10 if hot else 8, ink, true, -1, true)
