extends HBoxContainer
## Reuse the three metrics as the user moves between difficulties.
const UI := preload("res://pages/song_select/palette.gd")
const Style := preload("res://pages/downloads/style.gd")

func _ready() -> void:
	for icon in ["clock", "pulse", "note"]:
		var label := Label.new()
		var padding := StyleBoxEmpty.new()
		padding.content_margin_left = 36
		label.add_theme_stylebox_override("normal", padding)
		label.add_theme_color_override("font_color", Style.TEXT)
		label.add_theme_font_size_override("font_size", 22)
		label.draw.connect(_icon.bind(label, icon))
		add_child(label)

func _icon(label: Label, icon: String) -> void:
	UI.icon(label, icon, Vector2(12, label.size.y / 2), 24, Style.ACCENT)

func present(map: Dictionary) -> void:
	var seconds := int(map.get("seconds", 0))
	var bpm := float(map.get("bpm", 0))
	var notes := int(map.get("notes", 0))
	_metric(0, "%d:%02d" % [seconds / 60, seconds % 60] if seconds > 0 else "")
	_metric(1, tr("download.variable") if map.get("variable", false) else ("%d BPM" % roundi(bpm) if bpm > 0 and bpm < 10000 else ""))
	_metric(2, tr("download.note_count") % notes if notes > 0 else "")
	visible = seconds > 0 or bpm > 0 or notes > 0 or map.get("variable", false)

func _metric(index: int, value: String) -> void:
	var label := get_child(index) as Label
	label.text = value
	label.visible = not value.is_empty()
