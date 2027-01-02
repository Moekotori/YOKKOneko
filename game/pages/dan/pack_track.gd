extends Control
## The summary and individual downloads share the slanted course track silhouette.
const UI := preload("res://pages/song_select/palette.gd")
@export var summary := false
var _body := preload("res://pages/dan/pack_panel.tres")
var _band := UI.panel(Color("373b5d"), 12)

func _ready() -> void:
	_band.skew = Vector2(0.22, 0)
	if summary:
		_band.bg_color = UI.PINK
		_body = UI.panel(Color("fff4f9"), 13, Color("ffc9de"))
		_body.skew = _band.skew

func _draw() -> void:
	draw_style_box(_body, Rect2(13, 1, size.x - 26, size.y - 2))
	draw_style_box(_band, Rect2(13, 1, 70, size.y - 2))
	if summary:
		UI.icon(self, "trophy", Vector2(48, size.y * 0.5), 32, UI.INK)
