extends MenuButton
## Choose one catalog without using up a row of game tabs.
signal chosen(game: String)

const UI := preload("res://pages/song_select/palette.gd")
const Style := preload("res://pages/downloads/style.gd")
const NAMES := {"OsuMania": "osu!mania", "Bms": "BMS", "Pms": "PMS 9K", "Quaver": "Quaver",
	"Etterna": "Etterna", "StepMania": "StepMania", "Malody": "Malody Key"}
const CAPTIONS := {"Pms": "PMS  ·  pop'n 9K", "StepMania": "StepMania  ·  ITG / DDR", "Malody": "download.malody_menu"}
var game := "OsuMania"

func _ready() -> void:
	var menu := get_popup()
	Style.dropdown(self)
	for source: String in NAMES:
		menu.add_item(CAPTIONS.get(source, NAMES[source]))
		menu.set_item_metadata(menu.item_count - 1, source)
	menu.about_to_popup.connect(_focus_current, CONNECT_DEFERRED)
	menu.index_pressed.connect(func(i: int) -> void: chosen.emit(menu.get_item_metadata(i)))
	for state in ["normal", "pressed", "hover", "hover_pressed", "disabled"]:
		var hot: bool = state in ["pressed", "hover", "hover_pressed"]
		var box := UI.panel(Color(Style.ACCENT, 0.18 if hot else 0.09), 9)
		box.content_margin_left = 16
		box.content_margin_right = 40
		add_theme_stylebox_override(state, box)
	add_theme_color_override("font_color", Style.ACCENT)
	present(game)

static func display_name(value: String) -> String:
	return NAMES.get("OsuMania" if value == "OsuPacks" else value, value)

func _focus_current() -> void:
	var menu := get_popup()
	if menu.visible:
		menu.set_focused_item(_index())

func _index() -> int:
	return NAMES.keys().find("OsuMania" if game == "OsuPacks" else game)

func present(value: String) -> void:
	game = value
	text = display_name(value)
	Style.select_item(get_popup(), _index())
	queue_redraw()

func _draw() -> void:
	UI.icon(self, "up" if get_popup().visible else "down", Vector2(size.x - 21, size.y / 2), 19, Style.ACCENT)
