extends MenuButton
## Choose one catalog without using up a row of game tabs.
signal chosen(game: String)

const UI := preload("res://pages/song_select/palette.gd")
const Style := preload("res://pages/downloads/style.gd")
const GAMES := ["OsuMania", "Bms", "Quaver", "Etterna", "Malody"]
const NAMES := ["osu!mania", "BMS", "Quaver", "Etterna", "Malody Key"]
var game := "OsuMania"

func _ready() -> void:
	var menu := get_popup()
	Style.dropdown(self)
	for i in GAMES.size():
		var caption: String = NAMES[i]
		if GAMES[i] == "Etterna":
			caption = "Etterna  /  StepMania"
		elif GAMES[i] == "Malody":
			caption = "download.malody_menu"
		menu.add_item(caption)
	menu.index_pressed.connect(func(i: int) -> void: chosen.emit(GAMES[i]))
	add_theme_color_override("font_color", Style.ACCENT)
	present(game)

static func display_name(value: String) -> String:
	return NAMES[GAMES.find("OsuMania" if value == "OsuPacks" else value)]

func present(value: String) -> void:
	game = value
	var index := GAMES.find("OsuMania" if value == "OsuPacks" else value)
	text = display_name(value)
	Style.select_item(get_popup(), index)
	queue_redraw()

func _draw() -> void:
	var font := get_theme_font("font", "Button")
	var width := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, get_theme_font_size("font_size")).x
	UI.icon(self, "up" if get_popup().visible else "down", Vector2(width + 23, size.y / 2), 19, Style.ACCENT)
