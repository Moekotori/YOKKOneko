extends RefCounted

const UI := preload("res://pages/song_select/palette.gd")
const Difficulty := preload("res://themes/difficulty_colors.gd")
const BASE := Color("14131e")
const SURFACE := Color("262433")
const TEXT := Color("faf8ff")
const SECONDARY := Color("d3cfe2")
const DIM := Color("aca7bf")
const MINT := Color("85e8c7")
const WARNING := Color("ffc38a")
const ACCENT := UI.PINK
const PACK_TYPES := {"": "download.all", "keyboard": "download.keyboard", "itg": "ITG", "ddr": "DDR",
	"pad": "download.pad", "mixed": "download.mixed"}

static func problem_key(code: String) -> String:
	var key := "download." + code
	return key if TranslationServer.translate(key) != key else "download.service"

static func color_scale(game: String, rating: float, keys := 0) -> float:
	match game:
		"Bms": return rating * (0.16 if keys == 9 else 0.55)
		"Pms": return rating * 0.16
		"Etterna": return rating / Difficulty.MSD_PER_STAR
		"Quaver": return rating * 0.2
		_: return rating

static func rating_color(game: String, rating: float, keys: int) -> Color:
	return Difficulty.accent(color_scale(game, rating, keys))

static func rating_text(game: String, rating: float) -> String:
	if rating <= 0:
		return "—"
	if game in ["Bms", "Pms"]:
		return "Lv. " + String.num(rating, 2).trim_suffix(".0")
	return ("DR %.2f" if game == "Quaver" else "★ %.2f") % rating

static func difficulty_name(map: Dictionary) -> String:
	var mode := "%dK" % map.keys
	var title: String = map.name
	for prefix: String in ["[" + mode + "]", "(" + mode + ")", mode + " "]:
		if title.to_upper().begins_with(prefix):
			title = title.substr(prefix.length()).strip_edges()
			break
	return title if title else String(TranslationServer.translate("download.detail"))

static func artist(data: Dictionary) -> String:
	if data.get("songs", 0) > 0:
		var count: String = TranslationServer.translate("download.songs") % data.songs
		var kind: String = data.get("pack_type", "")
		if kind and PACK_TYPES.has(kind):
			return count + "   ·   " + TranslationServer.translate(PACK_TYPES[kind])
		return count
	return data.artist

static func chevron(button: BaseButton, direction: int) -> void:
	var middle := button.size / 2
	var color := Color("ffffff50") if button.disabled else (ACCENT if button.is_hovered() else Color("e0e2f3"))
	var dx := direction * 4
	button.draw_polyline(PackedVector2Array([middle + Vector2(-dx, -8), middle + Vector2(dx, 0),
		middle + Vector2(-dx, 8)]), color, 2.5, true)

static func dropdown(button: MenuButton) -> void:
	var menu := button.get_popup()
	var panel := UI.panel(Color("2a2739"), 12, Color("ffffff1a"), 1)
	panel.set_content_margin_all(10)
	menu.add_theme_stylebox_override("panel", panel)
	menu.add_theme_stylebox_override("hover", UI.panel(Color("ffffff12"), 7))
	menu.add_theme_font_override("font", button.get_theme_font("strong", "Song"))
	menu.add_theme_font_size_override("font_size", 21)
	menu.add_theme_constant_override("v_separation", 26)
	menu.add_theme_constant_override("h_separation", 13)
	menu.add_theme_constant_override("item_start_padding", 14)
	menu.add_theme_constant_override("item_end_padding", 18)
	menu.add_theme_color_override("font_color", TEXT)
	menu.add_theme_color_override("font_hover_color", ACCENT)
	button.add_theme_stylebox_override("pressed", StyleBoxEmpty.new())
	button.add_theme_stylebox_override("hover_pressed", StyleBoxEmpty.new())
	menu.popup_hide.connect(button.queue_redraw)
	button.about_to_popup.connect(button.queue_redraw)

static func select_item(menu: PopupMenu, index: int) -> void:
	for i in menu.item_count:
		menu.set_item_as_checkable(i, i == index)
		menu.set_item_checked(i, i == index)

static func browser(base: Theme) -> Theme:
	var theme := base.duplicate() as Theme
	var blank := StyleBoxEmpty.new()
	var underline := UI.panel(Color.TRANSPARENT, 0)
	underline.border_width_bottom = 3
	underline.border_color = ACCENT
	var focus := UI.panel(Color.TRANSPARENT, 7, Color("ffa1c2bd"), 2)
	for state in ["normal", "disabled", "hover", "pressed", "hover_pressed"]:
		theme.set_stylebox(state, "Button", underline if "pressed" in state else blank)
	theme.set_stylebox("focus", "Button", focus)
	theme.set_color("font_color", "Button", SECONDARY)
	theme.set_color("font_hover_color", "Button", TEXT)
	theme.set_color("font_focus_color", "Button", TEXT)
	theme.set_color("font_pressed_color", "Button", ACCENT)
	theme.set_color("font_hover_pressed_color", "Button", ACCENT)
	theme.set_color("font_disabled_color", "Button", Color(DIM, 0.5))
	theme.set_font("font", "Button", base.get_font("body", "Song"))
	theme.set_color("font_placeholder_color", "LineEdit", DIM)
	theme.set_color("caret_color", "LineEdit", ACCENT)
	theme.set_color("selection_color", "LineEdit", Color(ACCENT, 0.35))
	var tip := UI.panel(Color("1c1929fc"), 9, Color("f3dffd38"), 1)
	tip.set_content_margin_all(15)
	theme.set_stylebox("panel", "TooltipPanel", tip)
	theme.set_font_size("font_size", "TooltipLabel", 17)
	for state in ["normal", "focus", "read_only"]:
		var box := UI.panel(Color("191725"), 12)
		box.content_margin_left = 9
		box.content_margin_right = 9
		if state == "focus":
			box.set_border_width_all(1)
			box.border_color = Color(ACCENT, 0.44)
		theme.set_stylebox(state, "LineEdit", box)
	var track := UI.panel(Color.TRANSPARENT, 4)
	track.set_content_margin_all(4)
	theme.set_stylebox("scroll", "VScrollBar", track)
	for state in ["grabber", "grabber_highlight", "grabber_pressed"]:
		theme.set_stylebox(state, "VScrollBar", UI.panel(Color("56516b") if state == "grabber" else DIM, 4))
	return theme
