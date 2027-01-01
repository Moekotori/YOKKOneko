extends Label
## Official catalogue labels shared by the browser and details. Never infer from a filter.
const UI := preload("res://pages/song_select/palette.gd")
const COLORS := {
	"ranked": "8ee5ca", "approved": "8ee5ca", "qualified": "82def6", "loved": "ff92bf",
	"pending": "ffce85", "wip": "ffce85", "unranked": "c5d7e1", "graveyard": "b3bec7",
}
var _plate := UI.panel(Color.TRANSPARENT, 5)

func _ready() -> void:
	_plate.content_margin_left = 9
	_plate.content_margin_right = 9
	_plate.content_margin_top = 2
	_plate.content_margin_bottom = 2
	add_theme_stylebox_override("normal", _plate)
	uppercase = true

func present(status: String) -> void:
	text = label_key(status) if COLORS.has(status) else ""
	var ink := Color(COLORS.get(status, "ffffff"))
	add_theme_color_override("font_color", ink)
	_plate.bg_color = Color(ink, 0.115)
	visible = not text.is_empty()

static func label_key(status: String) -> String:
	# Use the same keys as the built-in status groups and filter tabs.
	return "WIP" if status == "wip" else status.capitalize()
