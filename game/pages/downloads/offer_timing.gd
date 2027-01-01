extends HBoxContainer
## Timing is shown only when supplied by the currently matching difficulties.
const Style := preload("res://pages/downloads/style.gd")
const UI := preload("res://pages/song_select/palette.gd")
var _compact := false

func _ready() -> void:
	for label: Label in [$BPM, $Duration]:
		var pad := StyleBoxEmpty.new()
		pad.content_margin_left = 22
		label.add_theme_stylebox_override("normal", pad)
		label.draw.connect(_draw_icon.bind(label))

func _draw_icon(label: Label) -> void:
	var glyph := "pulse" if label == $BPM else "clock"
	UI.icon(label, glyph, Vector2(8, label.size.y * 0.5), 16, Style.SECONDARY)

func fit(compact: bool, pixels: int) -> void:
	_compact = compact
	for label: Label in get_children():
		label.add_theme_font_size_override("font_size", pixels)
	_layout()

func present(data: Dictionary) -> void:
	var length := 0
	var tempo := -1
	for map: Dictionary in data.maps:
		length = maxi(length, map.get("seconds", 0))
		var bpm := roundi(map.get("bpm", 0))
		# A range of different BPMs has no single representative value.
		tempo = bpm if (tempo == -1 or tempo == bpm) and not map.get("variable", false) else 0
	$Duration.text = UI.clock(length) if length > 0 else ""
	$BPM.text = str(tempo) if tempo > 0 and tempo < 10000 else ""
	_layout()

func _layout() -> void:
	$Duration.visible = not $Duration.text.is_empty()
	$BPM.visible = not $BPM.text.is_empty()
	visible = not _compact and ($Duration.visible or $BPM.visible)

func description() -> String:
	return "  ".join([("BPM " + $BPM.text) if $BPM.text else "", $Duration.text]).strip_edges()
