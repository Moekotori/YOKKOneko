extends VBoxContainer
## Fit song titles within the artwork, preserving space for the artist and selected metrics.
const Style := preload("res://pages/downloads/style.gd")

func _ready() -> void:
	resized.connect(_fit_title)

func present(data: Dictionary) -> void:
	%Title.text = data.title
	%Title.tooltip_text = data.title
	_fit_title()
	%Artist.text = Style.artist(data)
	%Artist.tooltip_text = %Artist.text
	%Credit.text = _credit(data)
	%Credit.visible = not %Credit.text.is_empty()
	%Credit.tooltip_text = %Credit.text
	%Artist.visible = not %Artist.text.is_empty()
	%Stats.present({})

func select(map: Dictionary) -> void:
	%Stats.present(map)

func _fit_title() -> void:
	var font: Font = %Title.get_theme_font("font")
	var width := size.x - 10.0
	if width <= 0 or %Title.text.is_empty():
		return
	var full := font.get_string_size(%Title.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 72).x
	var px := 72
	if full > width:
		var fitted := floori(72 * width / full)
		px = fitted if fitted >= 49 else clampi(floori(fitted * 1.72), 38, 57)
	if px != %Title.get_theme_font_size("font_size"):
		%Title.add_theme_font_size_override("font_size", px)

func _credit(data: Dictionary) -> String:
	if data.game == "OsuPacks" and data.get("tag", ""):
		var by := tr("download.curated") % data.credit if data.credit else ""
		return by + ("    ·    " if by and data.summary else "") + data.summary
	if data.credit.is_empty() or data.game == "Etterna":
		return ""
	return tr("download.mapper") % data.credit if data.game in ["OsuMania", "Quaver"] else data.credit
