extends VBoxContainer
## Align the rows to the same diagonal as the painted column, keeping type upright.

const UI := preload("res://pages/song_select/palette.gd")
const Tile := preload("res://pages/play/mods/tile.gd")
const GLYPHS := {"tempo": "speed", "difficulty": "pulse", "chart": "piano", "challenge": "trophy"}
const INSET := 9.0
var _paper := UI.panel(Color("101122ef"), 13, Color.TRANSPARENT, 0, Color("07081945"), 9)
var _band := UI.panel(Color.TRANSPARENT, 13)
var _glyph: String
var _accent: Color
var _reveal: Tween

func _ready() -> void:
	sort_children.connect(_align)
	$Keys.sort_children.connect(_align)
	_band.corner_radius_bottom_left = 3
	_band.corner_radius_bottom_right = 3

func configure(group: String, accent: Color) -> void:
	$Header/Heading.text = "mods." + group
	$Header/Heading.modulate = accent
	_glyph = GLYPHS[group]
	_accent = accent
	_band.bg_color = Color("18192e").lerp(accent, 0.14)
	queue_redraw()

func _align() -> void:
	$Header.position.x = _skew($Header.size.y * 0.5)
	for tile: Control in $Keys.get_children():
		if tile.visible:
			tile.position.x = _skew($Keys.position.y + tile.position.y + tile.size.y * 0.5)
	queue_redraw()

func _skew(y: float) -> float:
	return (size.y * 0.5 - y) * Tile.SLOPE

func reveal(motion: bool) -> void:
	if _reveal:
		_reveal.kill()
	scale = Vector2.ONE
	modulate.a = 1.0
	if not motion or not is_visible_in_tree():
		return
	pivot_offset = Vector2(size.x * 0.5, size.y if get_index() % 2 == 0 else 0.0)
	scale = Vector2(1.0, 0.95)
	modulate.a = 0.0
	_reveal = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	var delay := get_index() * 0.022
	_reveal.tween_property(self, "scale", Vector2.ONE, 0.21).set_delay(delay)
	_reveal.tween_property(self, "modulate:a", 1.0, 0.15).set_delay(delay)

func _draw() -> void:
	var shift := Vector2(_skew(0) - INSET, 0)
	draw_set_transform_matrix(Transform2D(Vector2.RIGHT, Vector2(-Tile.SLOPE, 1), shift))
	var w := size.x + 2.0 * INSET
	var h: float = $Header.size.y
	var depth: float = $Keys.position.y + $Keys.size.y + INSET
	draw_style_box(_paper, Rect2(0, 0, w, depth))
	draw_style_box(_band, Rect2(0, 0, w, h))
	var corners := PackedVector2Array([Vector2(w - 207, 0), Vector2(w - 67, 0), Vector2(w, h),
		Vector2(w - 67, h), Vector2(w - 207, h)])
	var uv := PackedVector2Array()
	for p in corners:
		uv.append(Vector2((p.x - 196.0) * 1.75, p.y * 1.75) / UI.FACETS.get_size())
	var light := Color(_accent, 0.29)
	var fade := Color(_accent, 0.0)
	draw_polygon(corners, PackedColorArray([fade, light, fade, light, fade]), uv, UI.FACETS)
	draw_set_transform(Vector2.ZERO)
	UI.icon(self, _glyph, Vector2($Header.position.x + 24, h * 0.5), 30, _accent)
