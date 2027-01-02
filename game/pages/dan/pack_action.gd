extends Button
## Shared download actions for a course, a whole series or a single work.

const UI := preload("res://pages/song_select/palette.gd")
const Bar := preload("res://pages/song_select/bar_button.gd")
@export var compact := false
var _glyph := ""
var _tone := Color.TRANSPARENT
var _highlight := false
var _state := ""

func _ready() -> void:
	focus_mode = FOCUS_NONE
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	add_theme_font_override("font", Bar.TYPE)
	add_theme_font_size_override("font_size", 17)
	clip_text = true
	present(text, "source" if compact else "secondary")

func highlight(value: bool) -> void:
	if value == _highlight:
		return
	_highlight = value
	present(text, _state)

func present(label: String, state := "") -> void:
	_state = state
	text = label
	if compact:
		tooltip_text = label
		accessibility_name = label
	disabled = state in ["done", "queued", "downloading"]
	match state:
		"done":
			_style("check", UI.RANKS.A)
		"queued":
			_style("clock", Bar.TOOL)
		"downloading":
			_style("pulse" if compact else "download", Bar.ACCENT)
		"manual":
			_style("folder", Color("ffce85"))
		"source":
			_style("external", Color("ffce85"))
		"secondary":
			_style("", Bar.TOOL)
		_:
			_style("download", Color("e3e5ed"))

func _style(glyph: String, tone: Color) -> void:
	if _highlight:
		tone = Color("f34c8b") if compact and (not disabled or glyph == "pulse") else UI.INK
	if compact and glyph == "external" and not _highlight:
		tone = UI.MUTED
	if _glyph == glyph and _tone == tone:
		return
	_glyph = glyph
	_tone = tone
	queue_redraw()
	for state: String in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		var opacity := 0.08 if state == "normal" else 0.16
		if state == "disabled":
			opacity = 0.0 if glyph == "check" else 0.06
		if (compact or flat) and state in ["normal", "disabled"]:
			opacity = 0
		var face := UI.panel(Color(tone, opacity), 7)
		face.content_margin_left = 36 if glyph and not compact else 8
		face.content_margin_right = 8
		add_theme_stylebox_override(state, face)
		add_theme_color_override("font_color" if state == "normal" else "font_" + state + "_color", Color.TRANSPARENT if compact else tone)

func _draw() -> void:
	if compact:
		UI.icon(self, _glyph, size * 0.5, 30 if _highlight else 25, _tone)
	elif _glyph:
		var width := Bar.TYPE.get_string_size(tr(text), HORIZONTAL_ALIGNMENT_LEFT, -1, 17).x
		UI.icon(self, _glyph, Vector2(maxf(17, (size.x - width) * 0.5 - 5), size.y * 0.5), 19, _tone)
