extends RefCounted
## Menu typography is shared by the home page and the F8 preview.
const WIDE := preload("res://assets/fonts/audiowide.ttf")
const SERIF := preload("res://assets/fonts/title-serif.ttf")
const LATIN := preload("res://assets/fonts/outfit.ttf")
const HAN := preload("res://assets/fonts/menu-sc.ttf")
const MENU_HAN := preload("res://assets/fonts/MiSansVF.ttf")
const LOCAL_TITLE := preload("res://themes/fonts/semibold.tres")

static func apply(entries: Array[Button], style: int) -> void:
	var language := TranslationServer.get_locale().get_slice("_", 0)
	var bilingual := language != "en"
	var weight := TextServerManager.get_primary_interface().name_to_tag("wght")
	var latin := FontVariation.new()
	latin.base_font = LATIN
	latin.variation_opentype = {weight: 610.0}
	latin.spacing_glyph = 3 if style == 1 and bilingual else 0
	var han := FontVariation.new()
	han.base_font = MENU_HAN if style == 0 else HAN
	han.variation_opentype = {weight: 515.0 if style == 0 else 560.0}
	han.spacing_glyph = 2 if style == 2 else 0
	var local_font: Font = SERIF if style == 1 else han
	if language in ["ja", "ko"]:
		local_font = LOCAL_TITLE
	for row in entries:
		var caption := row.get_node("Caption") as HBoxContainer
		var english := caption.get_node("English") as Label
		var title := caption.get_node("Title") as Label
		title.visible = bilingual
		caption.move_child(title, 0 if style == 1 else 1)
		english.text = str(row.name) if style == 2 else row.name.to_upper()
		english.add_theme_font_override("font", WIDE if style == 0 else latin)
		english.add_theme_font_size_override("font_size", [52, 23, 56][style] if bilingual else 52)
		english.custom_minimum_size.x = 198 if style == 2 else 0
		title.add_theme_font_override("font", local_font)
		title.add_theme_font_size_override("font_size", [30, 51, 25][style])
		title.modulate.a = [0.91, 1.0, 0.84][style]
		english.modulate.a = 0.72 if bilingual and style == 1 else 1.0
