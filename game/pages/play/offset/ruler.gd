extends HSlider
## Pointer mapping and keyboard accessibility are provided by the native slider.
## Zoom around the selected value without moving the scale underneath a drag.

const UI := preload("res://pages/song_select/palette.gd")
const EARLY := Color("84caff")
const LATE := UI.PINK
const NEUTRAL := Color("f5f5ff")
const WELL := Color("101226")
const DIGITS := preload("res://themes/fonts/bold.tres")
const FINE_SPAN := 200
const DIVISIONS := 40
var _well := UI.panel(WELL, 20, Color("343754"))
var _handle := UI.panel(NEUTRAL, 9, Color.TRANSPARENT, 0, Color("070920b0"), 5)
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
	draw_style_box(_well, Rect2(Vector2.ZERO, size))
	var inset := get_theme_icon("grabber").get_width() * 0.5
	var span := size.x - inset * 2
	var baseline := size.y * 0.5
	var x := inset + span * ratio
	var origin := inset + span * clampf(-min_value / (max_value - min_value), 0.0, 1.0)
	var ink := tone(roundi(value))
	var hot := _down or has_focus(true) or get_viewport().gui_get_hovered_control() == self

	# Scrolling away from zero can put the entire visible range on one side.
	var low := WELL.lerp(tone(roundi(min_value)), 0.58)
	var high := WELL.lerp(tone(roundi(max_value)), 0.58)
	var left := Vector2(inset, baseline)
	var right := Vector2(size.x - inset, baseline)
	draw_polygon(PackedVector2Array([left + Vector2.UP * 4, right + Vector2.UP * 4,
			right + Vector2.DOWN * 4, left + Vector2.DOWN * 4]),
			PackedColorArray([low, high, high, low]))
	draw_circle(left, 4, low, true, -1, true)
	draw_circle(right, 4, high, true, -1, true)
	if x != origin:
		draw_line(Vector2(origin, baseline), Vector2(x, baseline), ink, 8)
	for i in DIVISIONS + 1:
		var t := float(i) / DIVISIONS
		var tick := roundi(lerpf(min_value, max_value, t))
		var at := inset + span * t
		var major := i % 5 == 0
		var lit := at >= minf(origin, x) and at <= maxf(origin, x)
		var color := tone(tick)
		if not major:
			color.a = 0.7 if lit else 0.42
		elif not lit and tick != 0:
			color = color.lerp(UI.MUTED, 0.35)
		var length := 25 if major else 10
		draw_line(Vector2(at, baseline - 13 - length), Vector2(at, baseline - 13),
				color, 3 if major else 2, true)
		if major:
			var label := "%+d" % tick if tick else "0"
			draw_string(DIGITS, Vector2(at - 34, baseline + 45), label, HORIZONTAL_ALIGNMENT_CENTER, 68, 18,
					color if lit or tick == 0 or i == 0 or i == DIVISIONS else UI.MUTED)

	var grip := Vector2(x, baseline)
	if hot:
		draw_circle(grip, 29, Color(ink, 0.13), true, -1, true)
	_handle.bg_color = ink
	draw_style_box(_handle, Rect2(grip - Vector2(11, 20), Vector2(22, 40)))
	draw_line(grip - Vector2(0, 9), grip + Vector2(0, 9), UI.INK, 3, true)
