extends Control
## Shared cover art for thumbnails, cards and the full-bleed detail view.
@export var panorama := false
const UI := preload("res://pages/song_select/palette.gd")
const PAIRS := [
	["e09783", "703246"], ["8badce", "294063"], ["aaa3e7", "473573"],
	["eac787", "a14d40"], ["91cfc4", "24546a"], ["c797b5", "7c3c66"]
]
var _art: Texture2D
var _previous: Texture2D
var _seed := 0
var _initial := ""
var _tag := ""
var _fade: Tween
var _opacity := 1.0:
	set(value):
		_opacity = value
		queue_redraw()

func _ready() -> void:
	texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS

func present(title: String, texture: Texture2D = null, motion := false, tag := "") -> void:
	if _fade:
		_fade.kill()
	_previous = _art if panorama and motion and texture else null
	_art = texture
	_seed = title.hash()
	_initial = title.strip_edges().left(1).to_upper()
	_tag = tag
	_opacity = 1.0
	if motion and texture:
		_fade = create_tween().set_trans(Tween.TRANS_SINE)
		_fade.tween_property(self, "_opacity", 1.0, 0.19).from(0.0)
		_fade.tween_callback(func() -> void: _previous = null)

func _draw() -> void:
	var w := size.x
	var h := size.y
	if w < 1 or h < 1:
		return
	var edge := minf(h * 0.17, 68)
	var shape := PackedVector2Array([Vector2(8, 0), Vector2(w, 0), Vector2(w - edge, h),
		Vector2(8, h), Vector2(3, h - 1.5), Vector2(0, h - 7), Vector2(0, 7), Vector2(3, 1.5)])
	if panorama:
		shape = PackedVector2Array([Vector2.ZERO, Vector2(w, 0), size, Vector2(0, h)])
	if _previous and _opacity < 1.0:
		_photo(shape, _previous, 1.0)
	elif _opacity < 1.0 or not _art:
		_fallback(shape)
	if _art:
		_photo(shape, _art, _opacity)
	if not panorama:
		draw_line(Vector2(w, 0), Vector2(w - edge, h), Color("ffffff29"), 1, true)

func _photo(shape: PackedVector2Array, texture: Texture2D, opacity: float) -> void:
	var pixels := texture.get_size()
	pixels *= maxf(size.x / pixels.x, size.y / pixels.y)
	var uv := PackedVector2Array()
	for point in shape:
		uv.append((point - size * 0.5) / pixels + Vector2(0.5, 0.5))
	draw_polygon(shape, PackedColorArray([Color(Color.WHITE, opacity)]), uv, texture)

func _fallback(shape: PackedVector2Array) -> void:
	var palette: Array = PAIRS[_seed % PAIRS.size()]
	var paper := Color(palette[0])
	var ink := Color(palette[1]).darkened(0.35)
	var fill := PackedColorArray()
	var uv := PackedVector2Array()
	for point in shape:
		fill.append(ink.lerp(paper, (point.x / size.x + 1.0 - point.y / size.y) * 0.22))
		uv.append(point / size * Vector2(0.6, 0.95) + Vector2(0.04 * (_seed % 10), 0.0))
	draw_polygon(shape, fill)
	draw_polygon(shape, PackedColorArray([Color(paper, 0.28)]), uv, UI.FACETS)
	if _tag:
		_pack(paper)
		return
	if _initial.is_empty():
		return
	var font := get_theme_font("strong", "Song")
	var pixels := roundi(minf(size.x, size.y) * (0.3 if panorama else 0.5))
	var center := Vector2(size.x * 0.40, size.y * 0.39) if panorama else size * Vector2(0.46, 0.5)
	var advance := font.get_string_size(_initial, HORIZONTAL_ALIGNMENT_LEFT, -1, pixels).x
	var baseline := (font.get_ascent(pixels) - font.get_descent(pixels)) * 0.5
	draw_string(font, center + Vector2(-advance * 0.5, baseline), _initial,
		HORIZONTAL_ALIGNMENT_LEFT, -1, pixels, Color("fffaffcf"))

func _pack(tint: Color) -> void:
	var font := get_theme_font("strong", "Song")
	var unit := minf(size.y, size.x * 0.75)
	var center := Vector2(size.x * 0.46, size.y * 0.5)
	for i in 3:
		var a := Vector2(size.x * 0.68 + i * unit * 0.072, 0)
		var b := a - Vector2(unit * 0.24, -size.y)
		var offset := Vector2(unit * 0.041, 0)
		draw_colored_polygon(PackedVector2Array([a, a + offset, b + offset, b]), Color(tint, 0.22))
	if panorama:
		unit *= 0.47
		center = size * Vector2(0.4, 0.38)
	UI.icon(self, "stack", center - Vector2(0, unit * 0.18), unit * 0.25, tint.lightened(0.6))
	var pixels := roundi(unit * 0.28)
	var width := font.get_string_size(_tag, HORIZONTAL_ALIGNMENT_LEFT, -1, pixels).x
	draw_string(font, center + Vector2(-width / 2, unit * 0.24), _tag,
		HORIZONTAL_ALIGNMENT_LEFT, -1, pixels, Color("fffaff"))
