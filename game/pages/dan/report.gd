extends Panel

const UI := preload("res://pages/song_select/palette.gd")
const PAGE_SIZE := 4
var _songs: Array
var _first := 0

func _ready() -> void:
	$Previous.pressed.connect(_page.bind(-PAGE_SIZE))
	$Next.pressed.connect(_page.bind(PAGE_SIZE))

func present(data: Dictionary) -> void:
	visible = not data.is_empty()
	if not visible:
		_songs = []
		return
	$Course.text = data.name
	$Course.tooltip_text = data.name
	$Verdict.text = tr("dan.verdict." + data.verdict)
	$Verdict.modulate = UI.RANKS.A if data.passed else UI.PINK
	$Verdict.tooltip_text = $Verdict.text
	var goal := "%s%%" % String.num(data.target, 2).trim_suffix(".0")
	if data.independent:
		goal += "    ·    " + tr("dan.progress") % [data.count, data.required]
		if data.completion != "Incomplete":
			goal += "    ·    " + tr("dan.verdict." + data.completion)
	else:
		goal += "    /    " + tr("dan.pause." + data.pause)
	$Rule.text = goal
	$Rule.tooltip_text = goal
	_songs = data.songs
	_first = 0
	_page(0)

func _page(step: int) -> void:
	_first += step
	$Previous.visible = _first > 0
	$Next.visible = _first + PAGE_SIZE < _songs.size()
	for item in $Songs.get_children():
		item.free()
	for i in range(_first, mini(_first + PAGE_SIZE, _songs.size())):
		var song: Dictionary = _songs[i]
		var slot := VBoxContainer.new()
		slot.size_flags_horizontal = SIZE_EXPAND_FILL
		slot.alignment = BoxContainer.ALIGNMENT_CENTER
		$Songs.add_child(slot)
		var title: String = song.title if song.title else tr("dan.untitled") % song.number
		_line(slot, "%02d    %s" % [song.number, title], UI.LIGHT, 19)
		_line(slot, "%.2f%%" % song.accuracy if song.accuracy >= 0 else "—", Color.WHITE, 29)
		_line(slot, "MISS   %d" % song.miss, UI.PINK if song.miss else UI.MUTED, 17)

func _line(slot: Control, value: String, tone: Color, pixels: int) -> void:
	var line := Label.new()
	line.auto_translate_mode = AUTO_TRANSLATE_MODE_DISABLED
	line.theme_type_variation = &"Heading"
	line.add_theme_font_size_override("font_size", pixels)
	line.clip_text = true
	line.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	line.text = value
	line.modulate = tone
	line.mouse_filter = MOUSE_FILTER_PASS
	line.tooltip_text = value
	slot.add_child(line)
