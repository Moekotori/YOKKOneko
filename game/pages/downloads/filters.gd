extends VBoxContainer

signal edited(text: String, problem: String, delay: float)
const Parser := preload("res://bridge/DownloadQuery.cs")
const UI := preload("res://pages/song_select/palette.gd")
const Style := preload("res://pages/downloads/style.gd")
const BMS_KEYS := {"0": "download.all", "5": "5K", "7": "7K", "10": "10K", "14": "14K"}
const OSU_KEYS := {"0": "download.all", "4": "4K", "7": "7K"}
const EXTENSIONS := {"": "download.all", "bms": ".bms", "bme": ".bme", "bml": ".bml", "bmson": ".bmson"}
const QUAVER_STATUS := {"ranked": "Ranked", "unranked": "Unranked"}
const HINTS := {"OsuMania": "download.osu_query", "OsuPacks": "download.osu_pack_query", "Bms": "download.bms_query",
	"Quaver": "download.quaver_query", "Etterna": "download.pack_query", "Malody": "download.malody_query"}
const RATINGS := {"OsuMania": "download.stars", "Bms": "download.level", "Quaver": "DR", "Etterna": "MSD"}
const STATUS := {"all": "download.all", "ranked": "Ranked", "loved": "Loved", "qualified": "Qualified",
	"pending": "Pending", "graveyard": "Graveyard"}
var query: LineEdit
var _parser := Parser.new()
var _value: Dictionary
var _game := "OsuMania"
var _busy := false
var _advanced := false
var _drafts: Dictionary[String, String] = {}

func _ready() -> void:
	%Rating.toggled.connect(_toggle)
	%Rating.draw.connect(_arrows)
	%Modes.chosen.connect(_key)
	%Category.chosen.connect(_category)
	%HideInstalled.toggled.connect(_hide_installed)
	%HideInstalled.draw.connect(_draw_check.bind(%HideInstalled))
	%PackInstalled.toggled.connect(_hide_installed)
	%PackInstalled.draw.connect(_draw_check.bind(%PackInstalled))
	%Tempo.committed.connect(_commit.bind("bpm"))
	%Length.committed.connect(_commit.bind("length"))
	%Notes.committed.connect(_commit.bind("notes"))
	for field: LineEdit in [%Minimum, %Maximum]:
		field.add_theme_stylebox_override("normal", StyleBoxEmpty.new())
		field.add_theme_color_override("font_placeholder_color", Style.SECONDARY)
		field.text_submitted.connect(func(_text: String) -> void: field.release_focus())
		field.focus_exited.connect(_commit_rating)
	%Range.preview.connect(_bounds)
	%Range.changed.connect(_range)
	%ClearRating.pressed.connect(_range.bind(-1.0, -1.0))
	%Reset.pressed.connect(func() -> void: _set_query(_value.word))

func attach(input: LineEdit) -> void:
	query = input
	query.text_changed.connect(func(_text: String) -> void: _notify(0.4))
	query.text_submitted.connect(func(_text: String) -> void: submit())
	for state in ["normal", "focus", "read_only"]:
		var box := query.get_theme_stylebox(state).duplicate() as StyleBoxFlat
		box.content_margin_left = 55
		box.content_margin_right = 16
		box.set_corner_radius_all(24)
		box.bg_color = Color("262940")
		if state == "focus":
			box.border_color = Color("ff9abc88")
		query.add_theme_stylebox_override(state, box)
	select_source("OsuMania", false)

func _draw() -> void:
	var y: float = size.y - $Gap.size.y
	draw_line(Vector2(0, y), Vector2(size.x, y), Color("ffffff14"), 1.0)

func _arrows() -> void:
	var rect: Vector2 = %Rating.size
	var color := Style.ACCENT if _advanced or %Rating.button_pressed else Style.SECONDARY
	UI.icon(%Rating, "sliders", Vector2(15, rect.y / 2), 21, color)
	UI.icon(%Rating, "up" if %Rating.button_pressed else "down", Vector2(rect.x - 14, rect.y / 2), 17, color)

func _draw_check(button: Button) -> void:
	var center := Vector2(11, button.size.y / 2)
	var color := Style.ACCENT if button.button_pressed else Style.SECONDARY
	button.draw_rect(Rect2(center - Vector2(8, 8), Vector2(16, 16)), color, false, 1.7, true)
	if button.button_pressed:
		UI.icon(button, "check", center, 16, color)

func _toggle(opened: bool) -> void:
	%Tray.visible = opened
	%Rating.queue_redraw()

func collapse() -> bool:
	if not %Tray.visible:
		return false
	%Rating.button_pressed = false
	%Rating.grab_focus()
	return true

func focus_query() -> void:
	query.grab_focus()
	query.select_all()

func select_source(game: String, load_page := true) -> void:
	if _game != game and load_page:
		_drafts[_game] = query.text
		query.text = _drafts.get(game, "")
	_game = game
	var bms := game == "Bms"
	var pack := game in ["Etterna", "OsuPacks"]
	var direct := game == "Malody"
	if direct or pack:
		%Rating.button_pressed = false
	$Quick.visible = not direct
	$Quick/Keys.visible = not pack
	$Quick/RatingBounds.visible = game != "OsuPacks"
	$Quick/Packs.visible = game == "OsuPacks"
	%Rating.visible = not pack
	%Modes.configure(BMS_KEYS if bms else OSU_KEYS, 64 if bms else 72)
	%Category.configure(EXTENSIONS if bms else (QUAVER_STATUS if game == "Quaver" else STATUS), 68 if bms else 56)
	%Tempo.caption = "download.peak_bpm" if bms else "BPM"
	%Length.visible = not bms
	%Caption.text = RATINGS.get(game, "")
	%PackInstalled.visible = pack
	query.placeholder_text = HINTS[game]
	if load_page:
		submit()
	else:
		_present()

func clear() -> void:
	%Rating.button_pressed = false
	query.text = ""
	_drafts.clear()
	_present()

func _present() -> void:
	_value = _parser.Read(_game, query.text)
	$Quick/Packs.text = "download.results" if _value.word else "download.latest_packs"
	%Modes.present(str(_value.keys), _busy)
	%Category.present(_value.category, _busy)
	var low: float = _value.minimum
	var high: float = _value.maximum
	%Range.present(_game, low, high)
	_bounds(low, high)
	%Maximum.placeholder_text = "%d+" % %Range.ceiling()
	%Tempo.present(_value.bpm, _busy)
	%Length.present(_value.length, _busy)
	%Notes.present(_value.notes, _busy)
	%HideInstalled.set_pressed_no_signal(_value.hideInstalled)
	%PackInstalled.set_pressed_no_signal(_value.hideInstalled)
	_advanced = _value.extraCount > 0
	%Rating.text = tr("download.filters") + "  %d" % _value.extraCount if _advanced else "download.filters"
	%Rating.add_theme_color_override("font_color", Style.ACCENT if _advanced else Style.SECONDARY)
	%Rating.queue_redraw()
	%Reset.disabled = _busy or not (_value.filtered or _value.problem != "")
	%Reset.modulate.a = 0.0 if %Reset.disabled else 1.0
	%Reset.mouse_filter = MOUSE_FILTER_IGNORE if %Reset.disabled else MOUSE_FILTER_STOP
	%ClearRating.disabled = _busy or (low < 0 and high < 0 and _value.problem == "")
	%ClearRating.modulate.a = 0.0 if %ClearRating.disabled else 1.0
	%ClearRating.mouse_filter = MOUSE_FILTER_IGNORE if %ClearRating.disabled else MOUSE_FILTER_STOP

func submit() -> void:
	_notify(0.0)

func _notify(delay: float) -> void:
	if _busy or not is_visible_in_tree():
		return
	_present()
	edited.emit(query.text.strip_edges(), _value.problem, delay)

func _set_query(text: String) -> void:
	if text == query.text:
		_present()
		return
	query.text = text
	query.caret_column = query.text.length()
	_notify(0.18)

func _bounds(low: float, high: float) -> void:
	%Minimum.text = "" if low < 0 else String.num(low, 2).trim_suffix(".0")
	%Maximum.text = "" if high < 0 else String.num(high, 2).trim_suffix(".0")

func _key(code: String) -> void:
	var selected := 0 if int(code) == _value.keys else int(code)
	_set_query(_parser.Compose(_game, query.text, selected, _value.minimum, _value.maximum))

func _category(code: String) -> void:
	if _game == "Bms" and code == _value.category:
		code = ""
	_set_query(_parser.SetCategory(_game, query.text, code))

func _hide_installed(enabled: bool) -> void:
	_set_query(_parser.SetHideInstalled(_game, query.text, enabled))

func hiding_installed() -> bool:
	return _value.hideInstalled

func _range(low: float, high: float) -> void:
	_set_query(_parser.Compose(_game, query.text, _value.keys, low, high))

func _commit_rating() -> void:
	_commit(%Minimum.text.strip_edges(), %Maximum.text.strip_edges(), _value.ratingField)

func _commit(low: String, high: String, field: String) -> void:
	if _busy or not is_visible_in_tree():
		return
	var text: String = _parser.SetBounds(_game, query.text, field, low, high)
	if _parser.Read(_game, text) != _value:
		_set_query(text)

func lock(busy: bool) -> void:
	_busy = busy
	%Range.disabled = busy
	query.editable = not busy
	%Minimum.editable = not busy
	%Maximum.editable = not busy
	%Rating.disabled = busy
	%HideInstalled.disabled = busy
	%PackInstalled.disabled = busy
	_present()
