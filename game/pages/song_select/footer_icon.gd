extends RefCounted
## Each column pairs a base with a moving layer, both on the same 64-unit grid.

const SHEET := preload("res://pages/song_select/footer_icons.svg")

static func paint(node: CanvasItem, glyph: String, center: Vector2, width: float, hover: float) -> void:
	var scale := width / 64.0
	match glyph:
		"mods":
			_layer(node, 0, 0, center, scale, -0.18 * hover)
			_layer(node, 0, 1, center + Vector2(2, -2) * hover, scale, 0.12 * hover)
		"speed":
			_layer(node, 1, 0, center, scale)
			_layer(node, 1, 1, center, scale, 0.54 * hover, Vector2(0, 7))
		"timing":
			_layer(node, 2, 0, center, scale)
			_layer(node, 2, 1, center + Vector2(4, -4) * hover, scale)
		"skin":
			_layer(node, 3, 0, center, scale, -0.12 * hover)
		"back":
			_layer(node, 4, 0, center, scale)
	node.draw_set_transform(Vector2.ZERO)

static func _layer(node: CanvasItem, column: int, row: int, center: Vector2,
		scale: float, angle := 0.0, pivot := Vector2.ZERO) -> void:
	node.draw_set_transform(center + pivot * scale, angle, Vector2.ONE * scale)
	node.draw_texture_rect_region(SHEET, Rect2(-Vector2(32, 32) - pivot, Vector2(64, 64)),
		Rect2(column * 128, row * 128, 128, 128))
