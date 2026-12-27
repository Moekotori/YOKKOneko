extends VBoxContainer
## Instantiated only after a pointer rests on the rating row.
const Style := preload("res://pages/downloads/style.gd")
const LIMIT := 7

func present(game: String, maps: Array) -> void:
	$Header/Count.text = str(maps.size())
	for i in mini(LIMIT, maps.size()):
		var map: Dictionary = maps[i]
		_cell("%dK" % map.keys, Style.DIM)
		var title := _cell(Style.difficulty_name(map), Style.TEXT)
		var width := title.get_minimum_size().x
		title.custom_minimum_size.x = clampf(width, 170, 330)
		title.clip_text = true
		title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		var rating := _cell(Style.rating_text(game, map.rating), Style.rating_color(game, map.rating, map.keys))
		rating.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	$More.visible = maps.size() > LIMIT
	$More.text = "+%d" % (maps.size() - LIMIT) if $More.visible else ""

func _cell(value: String, ink: Color) -> Label:
	var label := Label.new()
	label.auto_translate_mode = AUTO_TRANSLATE_MODE_DISABLED
	label.text = value
	label.add_theme_color_override("font_color", ink)
	label.add_theme_font_size_override("font_size", 17)
	$Rows.add_child(label)
	return label
