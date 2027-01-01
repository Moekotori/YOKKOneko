extends HBoxContainer
## A compact reading of the available charts. The bridge orders difficulties by rating.
const Style := preload("res://pages/downloads/style.gd")
var _bands := PackedFloat32Array()
var _display_count := 0
var _compact := false

func _ready() -> void:
	$Bands.draw.connect(_draw_bands)
	resized.connect(_layout)

func fit(compact: bool, pixels: int) -> void:
	_compact = compact
	$Timing.fit(compact, pixels)
	add_theme_constant_override("separation", 8 if compact else 11)
	for label: Label in [$Keys, $Summary]:
		label.add_theme_font_size_override("font_size", pixels)
	_layout()

func present(data: Dictionary) -> void:
	$Timing.present(data)
	$Status.present(data.get("status", ""))
	var counts: PackedStringArray = data.keys.split(" / ")
	$Keys.text = data.keys if counts.size() <= 3 else "%s … %s" % [counts[0], counts[-1]]
	$Keys.visible = not data.keys.is_empty()
	_bands.clear()
	for map: Dictionary in data.maps:
		if map.rating > 0:
			_bands.append(Style.color_scale(data.game, map.rating, map.keys))
	translate_summary(data)

func translate_summary(data: Dictionary) -> void:
	$Summary.text = data.credit if data.maps.is_empty() else data.rating
	if data.get("tag", ""):
		$Summary.text = data.summary
	var ink := Style.Difficulty.accent(_bands[0]) if _bands.size() == 1 else Style.SECONDARY
	if data.get("oversized", false):
		$Summary.text = tr("download.web_only") + "   ·   " + $Summary.text
		ink = Style.WARNING
	$Summary.add_theme_color_override("font_color", ink)
	visible = not data.maps.is_empty() or not $Summary.text.is_empty()
	_layout()

func timing() -> String:
	return $Timing.description()

func _layout() -> void:
	$Status.visible = not _compact and not $Status.text.is_empty()
	_display_count = mini(_bands.size(), 6 if _compact else 9)
	if _display_count > 1:
		# Give the numerical range priority over extra colour marks in narrow cards.
		var label := $Summary as Label
		var width := label.get_theme_font("font").get_string_size(label.text, HORIZONTAL_ALIGNMENT_LEFT, -1,
			label.get_theme_font_size("font_size")).x
		var gap := get_theme_constant("separation")
		var available := size.x - width - gap - 3
		for part: Control in [$Status, $Keys, $Timing]:
			if part.visible:
				available -= part.get_combined_minimum_size().x + gap
		_display_count = clampi(floori(available / 7), 0, _display_count)
	$Bands.visible = _display_count > 1
	$Bands.custom_minimum_size.x = _display_count * 7
	$Bands.queue_redraw()

func _draw_bands() -> void:
	var node := $Bands as Control
	var y := node.size.y * 0.5
	for i in _display_count:
		# Include both ends of the spectrum even for very large sets.
		var index := roundi(i * float(_bands.size() - 1) / maxi(1, _display_count - 1))
		var color := Style.Difficulty.accent(_bands[index])
		var p := Vector2(3.0 + i * 7.0, y)
		node.draw_line(p - Vector2(0, 5.0), p + Vector2(0, 5.0), color, 4.0, true)
		node.draw_circle(p - Vector2(0, 5.0), 2.0, color, true, -1, true)
		node.draw_circle(p + Vector2(0, 5.0), 2.0, color, true, -1, true)
