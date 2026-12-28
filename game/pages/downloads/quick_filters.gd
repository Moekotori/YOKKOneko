extends HBoxContainer
## Catalog terms in this row stay in English even when the rest of the UI is translated.
const Style := preload("res://pages/downloads/style.gd")
const BMS_KEYS := {"0": "download.all", "5": "5K", "7": "7K", "9": "9K", "10": "10K", "14": "14K"}
const QUICK_KEYS := {"0": "download.all", "4": "4K", "7": "7K"}
const EXTENSIONS := {"": "download.all", "bms": ".bms", "bme": ".bme", "bml": ".bml", "bmson": ".bmson", "pms": ".pms"}
const PMS_EXTENSIONS := {"": "download.all", "pms": ".pms", "bmson": ".bmson"}
const QUAVER_STATUS := {"ranked": "Ranked", "unranked": "Unranked"}
const RATINGS := {"OsuMania": "Stars", "Bms": "Level", "Pms": "Level", "Quaver": "DR", "Etterna": "MSD"}
const STATUS := {"all": "download.all", "ranked": "Ranked", "loved": "Loved", "qualified": "Qualified",
	"pending": "Pending", "graveyard": "Graveyard"}
const CATEGORIES := {"Bms": EXTENSIONS, "Pms": PMS_EXTENSIONS, "StepMania": Style.PACK_TYPES, "Quaver": QUAVER_STATUS}
@onready var _english := TranslationServer.get_translation_object("en")

func _ready() -> void:
	var value_box := Style.UI.panel(Color("171521b3"), 8, Color("ffffff1a"), 1)
	var value_focus := Style.UI.panel(Style.BASE, 8, Style.ACCENT, 1)
	for field: LineEdit in [%Minimum, %Maximum]:
		field.add_theme_stylebox_override("normal", value_box)
		field.add_theme_stylebox_override("focus", value_focus)
		field.add_theme_font_override("font", get_theme_font("strong", "Song"))
		field.add_theme_color_override("font_placeholder_color", Style.SECONDARY)
	%Range.preview.connect(preview)

func preview(low: float, high: float) -> void:
	_show_bound(%Minimum, low)
	_show_bound(%Maximum, high)

func _show_bound(field: LineEdit, value: float) -> void:
	field.text = "" if value < 0 else String.num(value, 2).trim_suffix(".0")
	field.add_theme_color_override("font_color", %Range.label_color(value))

func configure(game: String) -> void:
	visible = game not in ["Malody", "OsuPacks"]
	if not visible:
		return
	var bms := game in ["Bms", "Pms"]
	var pack := game in ["Etterna", "StepMania"]
	%ManiaKeys.visible = game == "OsuMania"
	add_theme_constant_override("separation", 52 if %ManiaKeys.visible else 100)
	$Keys.visible = not pack and game != "Pms"
	$Status.visible = game != "Etterna"
	$Status/StatusLabel.text = "Format" if bms else ("Pack type" if pack else "Status")
	$RatingBounds.visible = RATINGS.has(game)
	$PackHint.visible = game == "StepMania"
	%Modes.configure(_labels(BMS_KEYS if bms else QUICK_KEYS), 48 if bms else 58)
	%Category.configure(_labels(CATEGORIES.get(game, STATUS)), 54)
	%Caption.text = RATINGS.get(game, "")

func _labels(options: Dictionary) -> Dictionary:
	var labels := {}
	for code: String in options:
		var value: String = options[code]
		var label := _english.get_message(value)
		labels[code] = String(label) if label != &"" else value
	return labels
