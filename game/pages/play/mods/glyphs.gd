extends RefCounted

const SHEET := preload("res://pages/play/mods/icons.svg")

static func icon(index: int) -> AtlasTexture:
	var texture := AtlasTexture.new()
	texture.atlas = SHEET
	texture.region = Rect2(index % 8 * 80, floori(index / 8.0) * 80, 80, 80)
	texture.filter_clip = true
	return texture

static func panel(color: Color, radius: int, border := Color.TRANSPARENT) -> StyleBoxFlat:
	var style := StyleBoxFlat.new()
	style.bg_color = color
	style.set_corner_radius_all(radius)
	if border.a > 0:
		style.set_border_width_all(2)
		style.border_color = border
	return style
