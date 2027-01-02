extends "res://pages/song_select/bar_button.gd"
## Keep the wordmark animation local to the launch face. Group labels use plain ink.

const WORDMARK := preload("res://themes/fonts/round_display.tres")
const SURFACE := preload("res://pages/song_select/launch_surface.gdshader")
var _surface := ShaderMaterial.new()

func _ready() -> void:
	super._ready()
	_surface.shader = SURFACE
	resized.connect(_fit_surface)
	_fit_surface()

func _fit_surface() -> void:
	_surface.set_shader_parameter("compact_size", size)

func _draw() -> void:
	var hover := 0.0 if disabled else amount
	var center := size * 0.5
	center.y += 1.5 if is_pressed() else 0.0
	var branded := caption == "select.launch"
	material = _surface if branded and motion and not disabled else null
	var label := "YOKKO" if branded else tr(caption)
	var font := WORDMARK if branded else TYPE
	var px := font_size if branded else 22
	var ink := TOOL if disabled else BASE
	var paper := Color("303034") if disabled else PAPER.lerp(Color("d8f6fa"), hover)
	draw_rect(Rect2(Vector2.ZERO, size), paper)
	var width := font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	var start := roundf(center.x - (width + 18 + pixels) * 0.5)
	var baseline := roundf(center.y + (font.get_ascent(px) - font.get_descent(px)) * 0.5)
	draw_string(font, Vector2(start, baseline), label, HORIZONTAL_ALIGNMENT_LEFT, -1, px, ink)
	_draw_icon("forward", Vector2(size.x - start - pixels * 0.5 + 4 * hover, center.y), ink)
