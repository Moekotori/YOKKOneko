extends Control
## Metadata is captured from the actual round, including transformed layouts.

const UI := preload("res://pages/song_select/palette.gd")
var _rating: Dictionary

func _ready() -> void:
	$Rating.draw.connect(_draw_rating)

func set_cover(texture: Texture2D) -> void:
	$Cover.texture = texture
	$Artwork.texture = texture

func present(result: Dictionary, player: String) -> void:
	$Status.text = _line(player)
	$Status.visible = not $Status.text.is_empty()
	$Status.tooltip_text = player
	var title := _line(result.get("title", ""))
	var wrap: bool = _width($Title, title, 25) > $Title.size.x - 5
	$Title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART if wrap else TextServer.AUTOWRAP_OFF
	$Title.offset_bottom = 62 if wrap else 55
	$Credits.offset_top = 62 if wrap else 51
	_fit($Title, title, 36, 22)
	var artist := _line(result.get("artist", ""))
	var creator := _line(result.get("creator", ""))
	_fit($Credits, tr("select.artist") % [artist if artist else "—", creator] if creator else artist, 19, 16)
	var layout := _line(result.get("layout", ""))
	var difficulty := _line(result.get("version", ""))
	var level := _line(result.get("play_level", ""))
	var source: String = result.get("format", "")
	if source == "Etterna":
		source = "Etterna / StepMania"
	elif source == "Malody":
		source = "Malody Key"
	var name := layout
	if difficulty and difficulty != layout:
		name += "   " + difficulty
	if level and not level in difficulty and level.length() <= 12:
		name += "   Lv. " + level
	_rating = UI.score_rating(result)
	var facts := PackedStringArray()
	if source:
		facts.append(source)
	if result.get("end", 0) > 0:
		if result.practice and result.get("from", -1) >= 0:
			facts.append("%s – %s" % [UI.clock_ms(result.from), UI.clock_ms(result.to)])
		else:
			facts.append(UI.clock(result.end / 1000.0))
	if result.get("bpm", 0) > 0:
		facts.append("%s BPM" % String.num(result.bpm, 2).trim_suffix(".0"))
	if result.has("objects"):
		facts.append("%s %d" % [tr("download.notes"), result.objects])
	if result.get("holds", 0) > 0:
		facts.append("%s %d" % [tr("select.hold"), result.holds])
	if result.star_system and result.star_system != source:
		facts.append(result.star_system)
	_fit($Difficulty, name.strip_edges(), 26, 19)
	_fit($Stats, "  ·  ".join(facts), 19, 16)
	$Rating.queue_redraw()

static func _line(value: String) -> String:
	return value.replace("\n", " ").replace("\r", " ").strip_edges()

static func _width(label: Label, value: String, px: int) -> float:
	return label.get_theme_font("font").get_string_size(value, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x

static func _fit(label: Label, value: String, maximum: int, minimum: int) -> void:
	label.text = value
	label.tooltip_text = value
	var px := clampi(floori(maximum * (label.size.x - 5) / maxf(1, _width(label, value, maximum))), minimum, maximum)
	label.add_theme_font_size_override("font_size", px)

func _draw_rating() -> void:
	if _rating.is_empty():
		return
	UI.badge($Rating, Rect2(Vector2.ZERO, $Rating.size), _rating, false)
