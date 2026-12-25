extends PanelContainer

signal requested(index: int, difficulty: int)
signal source_requested(index: int)
const UI := preload("res://pages/song_select/palette.gd")
const MINT := Color("77efcb")
const BLUE := Color("82daf3")
var _website := false
var _bms := false
var _tone := UI.PINK
var _data: Dictionary
var _choice := -1
@onready var _popup := $Line/Rating.get_popup() as PopupMenu

func _ready() -> void:
	$Line/Fetch.pressed.connect(_pressed)
	$Line/Link.pressed.connect(func() -> void: source_requested.emit(get_index()))
	$Line/Rating.draw.connect(func() -> void:
		var size_px: Vector2 = $Line/Rating.size
		UI.icon($Line/Rating, "down", Vector2(size_px.x - 20, size_px.y / 2), 16, UI.LIGHT))
	$Line/Rating.about_to_popup.connect(_populate)
	_popup.id_pressed.connect(_choose)
	_popup.hide_on_checkable_item_selection = true
	_popup.add_theme_font_size_override("font_size", 20)
	_popup.add_theme_constant_override("v_separation", 18)
	_popup.add_theme_constant_override("item_start_padding", 12)
	_popup.add_theme_constant_override("item_end_padding", 18)
	var box := UI.panel(Color("1d213e"), 14, Color("515675"))
	box.set_content_margin_all(12)
	_popup.add_theme_stylebox_override("panel", box)
	_popup.add_theme_stylebox_override("hover", UI.panel(Color("45496a"), 8))
	_popup.min_size = Vector2i(325, 0)

func present(data: Dictionary, bms: bool, motion: bool) -> void:
	_data = data
	_bms = bms
	_tone = BLUE if bms else UI.PINK
	_popup.hide()
	_popup.clear()
	$Line/Text/Title.text = data.title
	$Line/Text/Title.tooltip_text = data.title
	$Line/Text/Artist.text = data.artist + ("   ·   " + data.credit if data.credit else "")
	$Line/Text/Artist.tooltip_text = $Line/Text/Artist.text
	$Line/Summary.text = data.summary
	$Line/Summary.tooltip_text = data.summary
	$Line/Summary.visible = data.maps.is_empty()
	$Line/Summary.add_theme_color_override("font_color", UI.MUTED)
	$Line/Rating.visible = not data.maps.is_empty()
	$Line/Stats.visible = not data.maps.is_empty()
	_website = data.file.is_empty() and not data.get("pending", false)
	$Line/Link.visible = data.page and not _website
	$Line/Link.motion = motion
	$Line/Fetch.tooltip_text = "download.source" if _website else ("download.resolve" if data.get("pending", false) else data.file)
	_choose(0)
	mark_saved(data.installed)
	show()

func _populate() -> void:
	_popup.clear()
	_popup.add_radio_check_item(tr("download.automatic"), 0)
	_popup.set_item_checked(0, _choice < 0)
	_popup.add_separator()
	for i in _data.maps.size():
		var map: Dictionary = _data.maps[i]
		var label := "%dK    %s     %s" % [map.keys, _rating(map.rating), map.name.left(38)]
		_popup.add_radio_check_item(label, i + 1)
		_popup.set_item_checked(i + 2, map.index == _choice)
		_popup.set_item_tooltip(i + 2, map.name)

func _rating(value: float) -> String:
	if value <= 0:
		return "—"
	return "Lv. " + String.num(value, 2).trim_suffix(".0") if _bms else "★ %.2f" % value

func _choose(id: int) -> void:
	var key: String = _data.keys
	var rating: String = _data.rating
	_choice = -1
	if not _data.maps.is_empty():
		var map: Dictionary = _data.maps[id - 1] # The last (hardest) chart sets the overview colour.
		if id > 0:
			_choice = map.index
			key = "%dK" % map.keys
			rating = _rating(map.rating)
		$Line/Rating.text = rating if rating else tr("download.choose")
		$Line/Rating.tooltip_text = tr("download.choose") if id == 0 else map.name
		var accent := UI.level(map.rating * (0.55 if _bms else 1.0))
		_style_button($Line/Rating, accent, id > 0, 24)
		var length := int(map.seconds)
		var stats := PackedStringArray()
		if map.get("variable", false):
			stats.append(tr("download.variable"))
		elif map.bpm > 0 and map.bpm < 10000:
			stats.append("%d BPM" % roundi(map.bpm))
		if length > 0:
			stats.append("%d:%02d" % [length / 60, length % 60])
		$Line/Stats.text = "\n".join(stats)
	if key.is_empty():
		key = "BMS" if _bms else "OSZ"
	var tone := Color("b8a1ff") if key == "7K" else _tone
	$Line/Key.text = key.replace(" / ", "/")
	$Line/Key.add_theme_font_size_override("font_size", 18 if key.length() > 3 else 22)
	$Line/Key.add_theme_color_override("font_color", tone)
	$Line/Key.add_theme_stylebox_override("normal", UI.panel(Color(tone, 0.12), 11))

func _style_button(button: Button, color: Color, selected: bool, margin := 0) -> void:
	var normal := UI.panel(Color(color, 0.18 if selected else 0.1), 12, color if selected else Color.TRANSPARENT)
	var over := UI.panel(Color(color, 0.23), 12, Color(color, 0.55))
	normal.content_margin_right = margin
	over.content_margin_right = margin
	button.add_theme_stylebox_override("normal", normal)
	button.add_theme_stylebox_override("hover", over)
	button.add_theme_stylebox_override("pressed", over)
	button.add_theme_color_override("font_color", color)
	button.add_theme_color_override("font_hover_color", color.lightened(0.25))
	button.add_theme_color_override("font_pressed_color", color.lightened(0.25))

func mark_saved(value: bool) -> void:
	$Line/Fetch.text = "download.select" if value else ("download.visit" if _website else "download.get")
	_style_button($Line/Fetch, MINT if value else (UI.MUTED if _website else _tone), false)

func lock(busy: bool) -> void:
	$Line/Fetch.disabled = busy
	$Line/Link.disabled = busy
	$Line/Rating.disabled = busy

func _pressed() -> void:
	if _website:
		source_requested.emit(get_index())
	else:
		requested.emit(get_index(), _choice)
