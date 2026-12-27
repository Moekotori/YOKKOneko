extends VBoxContainer
## Align the rows to the same diagonal as the painted column, keeping type upright.

const UI := preload("res://pages/song_select/palette.gd")
const Tile := preload("res://pages/play/mods/tile.gd")
const INSET := 10.0
var _paper := UI.panel(Color("121426ee"), 14, Color("ffffff12"))
var _band := UI.panel(Color.WHITE, 12)
var _reveal: Tween
var _spacious := false

func _ready() -> void:
	sort_children.connect(_align)
	$Keys.sort_children.connect(_align)
	_band.corner_radius_bottom_left = 5
	_band.corner_radius_bottom_right = 5

func configure(group: String, accent: Color) -> void:
	$Header/Heading.text = "mods." + group
	_band.bg_color = accent

func set_spacious(value: bool) -> void:
	if _spacious == value:
		return
	_spacious = value
	$Keys.add_theme_constant_override("separation", 11 if value else 7)
	$Header.custom_minimum_size.y = 63 if value else 54
	for tile in $Keys.get_children():
		tile.set_spacious(value)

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
	# Keep the facet pattern on the trailing edge, clear of every locale's heading.
	var corners := PackedVector2Array([Vector2(w - 169, 0), Vector2(w - 12, 0),
		Vector2(w - 12, h), Vector2(w - 169, h)])
	var uv := PackedVector2Array()
	for p in corners:
		uv.append(p / UI.FACETS.get_size())
	var light := Color(1, 1, 1, 0.30)
	draw_polygon(corners, PackedColorArray([Color.TRANSPARENT, light, light, Color.TRANSPARENT]), uv, UI.FACETS)
