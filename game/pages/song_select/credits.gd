extends Control
## Only the two names are search targets. The pen and format stay outside their hit areas.

signal filter_requested(field: String, value: String)

const UI := preload("res://pages/song_select/palette.gd")
@onready var artist: Button = $Artist
@onready var mapper: Button = $Mapper
var _format := ""

func _ready() -> void:
	artist.add_theme_font_override("font", get_theme_font("strong", "Song"))
	artist.pressed.connect(func() -> void: filter_requested.emit("artist", artist.text))
	mapper.pressed.connect(func() -> void: filter_requested.emit("mapper", mapper.text))

func present(chart: Dictionary, compact: bool) -> void:
	var width := 659.0 if compact else 860.0
	var suffix: String = chart.get("format", "")
	if suffix and chart.get("lanes", 0) == 7 and chart.get("source_keys", 0) == 5 and not chart.get("scratch", false):
		suffix += "  5K → 7K"
	if artist.text == chart.artist and mapper.text == chart.creator and size.x == width and _format == suffix:
		return
	size.x = width
	_set_name(artist, chart.artist, 405.0)
	mapper.position.x = artist.get_rect().end.x + 76.0 if artist.visible else artist.position.x + 32.0
	_set_name(mapper, chart.creator, minf(379.0, size.x - mapper.position.x))
	_format = suffix
	queue_redraw()

func _set_name(button: Button, value: String, limit: float) -> void:
	button.visible = not value.strip_edges().is_empty()
	button.text = value
	var font := button.get_theme_font("font")
	var px := button.get_theme_font_size("font_size")
	var width := ceilf(font.get_string_size(value, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x)
	button.offset_right = button.offset_left + minf(width, limit)
	button.tooltip_text = value if width > limit else ""

func _draw() -> void:
	if mapper.visible:
		if artist.visible:
			var separator := artist.get_rect().end.x + 23.0
			draw_line(Vector2(separator, 12), Vector2(separator, 30), Color("e0e2f360"), 1.5)
		UI.icon(self, "pen", Vector2(mapper.position.x - 21, 21), 21, UI.LIGHT)
	if _format:
		var x := mapper.get_rect().end.x if mapper.visible else artist.get_rect().end.x + 42.0
		var suffix := "   ·   " + _format if mapper.visible else _format
		if size.x > x:
			draw_string(get_theme_font("body", "Song"), Vector2(x, 28), suffix,
					HORIZONTAL_ALIGNMENT_LEFT, size.x - x, 19, Color("c4cae4"))
