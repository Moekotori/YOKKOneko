extends Control
## Give all recycled cards the same title face without changing the shared theme.

func _ready() -> void:
	if not OS.has_feature("windows"):
		return
	var heading := get_theme_font(&"font", &"Heading") as FontVariation
	if not heading:
		return
	# Avoid repeated system font discovery for musical notes, hearts and other
	# title symbols. Packaged Latin, Japanese, Korean and Chinese faces win first.
	var symbols := SystemFont.new()
	symbols.font_names = PackedStringArray(["Segoe UI Symbol"])
	var fallbacks := heading.fallbacks.duplicate()
	fallbacks.append(symbols)
	var card_heading := heading.duplicate() as FontVariation
	card_heading.fallbacks = fallbacks
	theme = Theme.new()
	theme.set_type_variation(&"Heading", &"Label")
	theme.set_font(&"font", &"Heading", card_heading)
