extends "res://pages/song_select/action.gd"
## The icon shares the footer baseline. Keep a full hit target even in compact mode.
const Style := preload("res://pages/downloads/style.gd")
const DOWNLOAD := preload("res://pages/downloads/quick_download.svg")
var _footer := 43
var _backing := UI.panel(Color.TRANSPARENT, 7)

func fit(footer: int, compact: bool) -> void:
	_footer = footer
	offset_left = -44 if compact else -52
	pixels = 17 if compact else 19
	queue_redraw()

func _draw() -> void:
	var height := float(_footer) if _footer else size.y
	var center := Vector2(size.x * 0.5, size.y - height * 0.5)
	var glow := 0.0 if disabled else amount
	var pad := Vector2(17, minf(15, height * 0.5 - 3))
	var rect := Rect2(center - pad, pad * 2)
	if _footer:
		draw_line(Vector2(3, center.y - 8), Vector2(3, center.y + 8), Color("ffffff26"))
	if glow > 0 or not _footer:
		_backing.bg_color = Color(Style.ACCENT, glow * 0.12) if _footer else Color(Style.BASE, 0.72)
		draw_style_box(_backing, rect)
	if has_focus(true):
		draw_style_box(_focus, rect)
	var color := active_color if active else Style.SECONDARY.lerp(Style.ACCENT, glow)
	if disabled and not active:
		color.a = 0.45
	if glyph == "download":
		var extent := Vector2.ONE * pixels
		draw_texture_rect(DOWNLOAD, Rect2(center - extent * 0.5, extent), false, color)
	else:
		UI.icon(self, glyph, center, pixels, color)
