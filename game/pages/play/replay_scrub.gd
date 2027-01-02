extends "res://pages/play/speed_rail.gd"
## Pointer preview follows the native grabber inset. Only a release requests a seek.
const UI := preload("res://pages/song_select/palette.gd")
const Response := preload("res://components/motion/response.gd")
var _origin := 0.0
var _at := 0.0
var _stamp := ""
var _bubble := UI.panel(Color("10141d"), 4)
@onready var _hint := Response.new(self)

func _ready() -> void:
	super()
	gui_input.connect(_preview)
	mouse_exited.connect(_hint.move.bind(0.0, 0.09))
	drag_started.connect(_start)
	hidden.connect(cancel)

func _start() -> void:
	_origin = ratio
	_hint.reset()

func cancel() -> void:
	_down = false
	_hint.reset()
	queue_redraw()

func _preview(event: InputEvent) -> void:
	if _down or not event is InputEventMouseMotion or event.button_mask != 0:
		return
	var inset := get_theme_icon("grabber").get_width() * 0.5
	# Godot's Slider truncates the click to a local pixel before applying the inset.
	_at = clampf(floorf(event.position.x), inset, size.x - inset)
	var fraction := inverse_lerp(inset, size.x - inset, _at)
	_stamp = UI.clock_ms(roundi(lerpf(min_value, max_value, fraction)))
	_hint.move(1.0, 0.11)
	queue_redraw()

func _draw() -> void:
	super()
	var inset := get_theme_icon("grabber").get_width() * 0.5
	var y := size.y * 0.5
	if _down:
		var x := lerpf(inset, size.x - inset, _origin)
		if absf(_origin - ratio) * (size.x - 2 * inset) > 10:
			draw_line(Vector2(x + 1.8, y - 7), Vector2(x - 1.8, y + 7), Color("ffffffbe"), 2, true)
	elif _hint.amount > 0.0:
		var font := get_theme_font("font", "Clock")
		var width := font.get_string_size(_stamp, HORIZONTAL_ALIGNMENT_LEFT, -1, 15).x + 16
		var left := clampf(_at - width * 0.5, 0, size.x - width)
		var top := y - 32 + 2 * (1.0 - _hint.amount)
		_bubble.bg_color = Color("10141d", _hint.amount)
		draw_style_box(_bubble, Rect2(left, top, width, 24))
		draw_string(font, Vector2(left, top + 17), _stamp, HORIZONTAL_ALIGNMENT_CENTER,
				width, 15, Color(accent, _hint.amount))
		draw_line(Vector2(_at, y - 7), Vector2(_at, y + 7), Color(Color.WHITE, _hint.amount), 2, true)
