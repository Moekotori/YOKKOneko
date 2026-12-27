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
	var shape := PackedVector2Array([Vector2.ZERO, Vector2(w, 0), size, Vector2(0, h)])
	if not panorama:
		shape = _rounded()
	if _previous and _opacity < 1.0:
		_photo(shape, _previous, 1.0)
	elif _opacity < 1.0 or not _art:
		_fallback(shape)
	if _art:
		_photo(shape, _art, _opacity)

func _rounded() -> PackedVector2Array:
	var points := PackedVector2Array()
	var radius := minf(7, minf(size.x, size.y) * 0.25)
	var corners := [Vector2(radius, radius), Vector2(size.x - radius, radius),
		size - Vector2.ONE * radius, Vector2(radius, size.y - radius)]
	for i in 4:
		for j in 6:
			points.append(corners[i] + Vector2.from_angle(PI + (i + j / 5.0) * PI * 0.5) * radius)
	return points

func _photo(shape: PackedVector2Array, texture: Texture2D, opacity: float) -> void:
	var pixels := texture.get_size()
	pixels *= maxf(size.x / pixels.x, size.y / pixels.y)
	var focus := Vector2(0.5, 0.16 if panorama else 0.28)
	var uv := PackedVector2Array()
	for point in shape:
		uv.append((point - size * focus) / pixels + focus)
	draw_polygon(shape, PackedColorArray([Color(Color.WHITE, opacity)]), uv, texture)

func _fallback(shape: PackedVector2Array) -> void:
	var palette: Array = PAIRS[_seed % PAIRS.size()]
	var paper := Color(palette[0])
	var ink := Color(palette[1]).darkened(0.35)
	var fill := PackedColorArray()
	var uv := PackedVector2Array()
	for point in shape:
		var tint := ink.lerp(paper, (point.x / size.x + 1.0 - point.y / size.y) * 0.22)
		fill.append(tint)
		uv.append(point / size * Vector2(0.6, 0.95) + Vector2(0.04 * (_seed % 10), 0.0))
	draw_polygon(shape, fill)
	draw_polygon(shape, PackedColorArray([Color(paper, 0.10)]), uv, UI.FACETS)
	if panorama:
		return
	var caption := _tag if _tag else _initial
	if caption.is_empty():
		return
	var font := get_theme_font("body", "Song")
	var pixels := roundi(minf(size.x * 0.23, size.y * 0.50))
	if _tag:
		pixels = mini(pixels, roundi(0.21 * size.y))
	var width := size.x
	var measured := font.get_string_size(caption, HORIZONTAL_ALIGNMENT_LEFT, -1, pixels).x
	if measured > width:
		pixels = maxi(1, floori(pixels * width / measured))
	var base := size.y * 0.5 + (font.get_ascent(pixels) - font.get_descent(pixels)) * 0.5
	draw_string(font, Vector2(0, base), caption, HORIZONTAL_ALIGNMENT_CENTER, width, pixels, Color("fffaffda"))
