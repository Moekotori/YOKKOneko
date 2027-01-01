extends VBoxContainer
## Fit song titles within the artwork, preserving space for the artist and selected metrics.
const Style := preload("res://pages/downloads/style.gd")
var _data: Dictionary

func _ready() -> void:
	resized.connect(_fit)

func present(data: Dictionary) -> void:
	_data = data
	%Title.text = data.title
	%Title.tooltip_text = data.title
	_translate()

func clear() -> void:
	_data = {}

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and not _data.is_empty():
		_translate()

func _translate() -> void:
	%Artist.text = Style.artist(_data)
	%Artist.tooltip_text = %Artist.text
	%Artist.visible = not %Artist.text.is_empty()
	%Credit.text = _credit(_data)
	%Credit.visible = not %Credit.text.is_empty()
	%Credit.tooltip_text = %Credit.text
	$Byline/Dot.visible = %Artist.visible and %Credit.visible
	_fit()

func _fit() -> void:
	if size.x <= 0.0 or %Title.text.is_empty():
		return
	var artist_font: Font = %Artist.get_theme_font("font")
	var artist_width := artist_font.get_string_size(%Artist.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 27).x
	%Artist.custom_minimum_size.x = minf(ceilf(artist_width + 3), size.x * (0.60 if %Credit.visible else 1.0))
	var font: Font = %Title.get_theme_font("font")
	var width := font.get_string_size(%Title.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 66).x
	var fitted := floori(66 * (size.x - 6) / maxf(width, 1))
	var px := mini(66, fitted) if fitted >= 46 else clampi(floori(fitted * 1.78), 34, 48)
	if px != %Title.get_theme_font_size("font_size"):
		%Title.add_theme_font_size_override("font_size", px)

func _credit(data: Dictionary) -> String:
	if data.game == "OsuPacks" and data.get("tag", ""):
		var by := tr("download.curated") % data.credit if data.credit else ""
		return by + ("    ·    " if by and data.summary else "") + data.summary
	if data.credit.is_empty() or data.game in ["Etterna", "StepMania"]:
		return ""
	return tr("download.mapper") % data.credit if data.game in ["OsuMania", "Quaver"] else data.credit
