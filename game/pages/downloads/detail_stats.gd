extends HBoxContainer
## Place labels above their values; absent metadata takes no space.
const UI := preload("res://pages/song_select/palette.gd")
const Style := preload("res://pages/downloads/style.gd")
const LABELS := ["download.duration", "BPM", "download.notes"]
const ICONS := ["clock", "pulse", "note"]

func _ready() -> void:
	for i in LABELS.size():
		var label := Label.new()
		label.size_flags_horizontal = SIZE_EXPAND_FILL
		label.size_flags_vertical = SIZE_EXPAND_FILL
		label.custom_minimum_size.y = 90
		var padding := StyleBoxEmpty.new()
		padding.content_margin_top = 37
		label.add_theme_stylebox_override("normal", padding)
		label.vertical_alignment = VERTICAL_ALIGNMENT_BOTTOM
		label.add_theme_color_override("font_color", Style.TEXT)
		label.add_theme_font_size_override("font_size", 36)
		label.draw.connect(_caption.bind(label, i))
		add_child(label)

func _caption(label: Label, index: int) -> void:
	UI.icon(label, ICONS[index], Vector2(11, 14), 22, Style.DIM)
	label.draw_string(get_theme_font("body", "Song"), Vector2(33, 21), tr(LABELS[index]),
		HORIZONTAL_ALIGNMENT_LEFT, label.size.x - 33, 19, Style.SECONDARY)

func present(map: Dictionary) -> void:
	var seconds := int(map.get("seconds", 0))
	var bpm := float(map.get("bpm", 0))
	var notes := int(map.get("notes", 0))
	_metric(0, "%d:%02d" % [seconds / 60, seconds % 60] if seconds > 0 else "")
	_metric(1, "download.variable" if map.get("variable", false) else (str(roundi(bpm)) if bpm > 0 and bpm < 10000 else ""))
	_metric(2, str(notes) if notes > 0 else "")
	visible = get_child(0).visible or get_child(1).visible or get_child(2).visible

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		for i in LABELS.size():
			_metric(i, get_child(i).text)

func _metric(index: int, value: String) -> void:
	var label := get_child(index) as Label
	label.text = value
	label.accessibility_name = tr(LABELS[index]) + " " + tr(value)
	label.queue_redraw()
	label.visible = not value.is_empty()
