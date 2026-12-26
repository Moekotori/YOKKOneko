extends HSlider
## Pointer mapping and keyboard accessibility are provided by the native slider.
## Zoom around the selected value without moving the scale underneath a drag.

const EARLY := Color("1967da")
const LATE := Color("ec2f78")
const NEUTRAL := Color("173268")
const DIGITS := preload("res://themes/fonts/bold.tres")
const FINE_SPAN := 200
const DIVISIONS := 40
var _down := false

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

func _draw() -> void:
	var inset: float = get_theme_icon("grabber").get_width() * 0.5
	var span := size.x - inset * 2
	var baseline := 48.0
	var x := inset + span * ratio
	var origin := inset + span * clampf(-min_value / (max_value - min_value), 0.0, 1.0)
	var ink := tone(roundi(value))
	var hot := _down or has_focus(true) or get_viewport().gui_get_hovered_control() == self
	draw_line(Vector2(inset, baseline), Vector2(size.x - inset, baseline), Color("dce6f6"), 5, true)
	if value != 0:
		draw_line(Vector2(origin, baseline), Vector2(x, baseline), ink, 5, true)
	for i in DIVISIONS + 1:
		var t := float(i) / DIVISIONS
		var tick := roundi(lerpf(min_value, max_value, t))
		var at := inset + span * t
		var major := i % 5 == 0
		var lit := at >= minf(origin, x) and at <= maxf(origin, x)
		var color := ink if lit else (Color("768eb8") if major else Color("bdcce3"))
		var length := 26 if major else 12
		if tick == 0:
			color = NEUTRAL
			length = 31
		draw_line(Vector2(at, baseline - length), Vector2(at, baseline - 9), color, 3 if major else 2, true)
		if major:
			var label := "%+d" % tick if tick else "0"
			draw_string(DIGITS, Vector2(at - 34, baseline + 38), label, HORIZONTAL_ALIGNMENT_CENTER, 68, 18,
					color if lit or tick == 0 else Color("5f769d"))
	var grip := Vector2(x, baseline)
	draw_line(grip - Vector2(0, 39), grip, ink, 3.0, true)
	draw_colored_polygon(PackedVector2Array([grip + Vector2(-8, -43), grip + Vector2(8, -43),
			grip + Vector2(0, -33)]), ink)
	draw_circle(grip, 23 if hot else 18, Color(ink, 0.14), true, -1, true)
	draw_circle(grip, 14 if hot else 12, ink, true, -1, true)
	draw_circle(grip, 7, Color.WHITE, true, -1, true)
