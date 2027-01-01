extends VBoxContainer

signal edited(text: String, problem: String, delay: float)
const Parser := preload("res://bridge/DownloadQuery.cs")
const UI := preload("res://pages/song_select/palette.gd")
const Style := preload("res://pages/downloads/style.gd")
const HINTS := {"OsuMania": "download.osu_query", "OsuPacks": "download.osu_pack_query", "Bms": "download.bms_query",
	"Quaver": "download.quaver_query", "Etterna": "download.pack_query", "Malody": "download.malody_query",
	"StepMania": "download.step_query", "Pms": "download.pms_query"}
@onready var query: LineEdit = %Query
var _parser := Parser.new()
var _value: Dictionary
var _game := "OsuMania"
var _busy := false
var _advanced := false
var _drafts: Dictionary[String, String] = {}

func _ready() -> void:
	%Search.pressed.connect(submit)
	%Rules.requested.connect(_insert_rule)
	_setup_query()
	%Rating.toggled.connect(_toggle)
	%Rating.draw.connect(_arrows)
	%Modes.chosen.connect(_key)
	%ManiaKeys.chosen.connect(_key)
	%Category.chosen.connect(_category)
	%HideInstalled.toggled.connect(_hide_installed)
	%HideInstalled.draw.connect(_draw_check)
	$SearchRow/Query/Shortcut.add_theme_stylebox_override("normal", UI.panel(Color("ffffff0d"), 6, Color("ffffff1a"), 1))
	var toggle := StyleBoxEmpty.new()
	toggle.content_margin_left = 47
	for state in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		%HideInstalled.add_theme_stylebox_override(state, toggle)
		var ink := Color(Style.ACCENT, 0.16) if "pressed" in state else Color("ffffff14" if state == "hover" else "ffffff0a")
		var button := UI.panel(ink, 10, Color("ffffff1c"), 1)
		button.content_margin_left = 43
		button.content_margin_right = 36
		%Rating.add_theme_stylebox_override(state, button)
	%Tempo.committed.connect(_commit.bind("bpm"))
	%Length.committed.connect(_commit.bind("length"))
	%Notes.committed.connect(_commit.bind("notes"))
	for field: LineEdit in [%Minimum, %Maximum]:
		field.text_submitted.connect(func(_text: String) -> void: field.release_focus())
		field.focus_exited.connect(_commit_rating)
	%Range.changed.connect(_range)
	%ClearRating.pressed.connect(_range.bind(-1.0, -1.0))
	%Reset.pressed.connect(reset_filters)

func reset_filters() -> void:
	_set_query(_value.word)

func rules_visible() -> bool:
	return %Rules.is_open() or %ManiaKeys.is_open()

func _insert_rule(example: String) -> void:
	if _busy or not is_visible_in_tree():
		return
	if example == "installed=yes":
		_set_query(_parser.SetOnlyInstalled(_game, query.text, not _value.onlyInstalled))
		query.grab_focus()
		return
	var text := query.text.strip_edges()
	var start := text.length() + (0 if text.is_empty() else 1)
	if start + example.length() > query.max_length:
		return
	_set_query(text + (" " if start else "") + example)
	query.grab_focus()
	var begin := 1 if example.begins_with("-") else example.find("=") + 1
	var quote := 1 if example.ends_with('"') else 0
	query.select(start + begin + quote, query.text.length() - quote)

func has_filters() -> bool:
	return _value.filtered or _value.problem != ""

func set_motion(enabled: bool) -> void:
	%Search.motion = enabled
	%Rules.set_motion(enabled)
	%ClearRating.motion = enabled

func _setup_query() -> void:
	query.text_changed.connect(func(_text: String) -> void: _notify(0.4))
	query.text_submitted.connect(func(_text: String) -> void: submit())
	for state in ["normal", "focus", "read_only"]:
		var box := UI.panel(Color.TRANSPARENT, 11)
		box.content_margin_left = 55
		box.content_margin_right = 16
		box.bg_color = Color("12111ef2") if state == "focus" else Color("14131fca")
		box.set_border_width_all(1)
		box.border_color = Color(Style.ACCENT, 0.62) if state == "focus" else Color("ffffff21")
		query.add_theme_stylebox_override(state, box)
	select_source("OsuMania", false)

func _arrows() -> void:
	var rect: Vector2 = %Rating.size
	var color := Style.ACCENT if _advanced or %Rating.button_pressed else Style.SECONDARY
	UI.icon(%Rating, "sliders", Vector2(24, rect.y / 2), 21, color)
	UI.icon(%Rating, "up" if %Rating.button_pressed else "down", Vector2(rect.x - 20, rect.y / 2), 17, color)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_filter_label()
		%HideInstalled.queue_redraw()

func _filter_label() -> void:
	%Rating.text = tr("download.filters") + "  %d" % _value.extraCount if _advanced else "download.filters"

func _draw_check() -> void:
	var button := %HideInstalled as Button
	var font := button.get_theme_font("font")
	var width := font.get_string_size(tr(button.text), HORIZONTAL_ALIGNMENT_LEFT, -1, button.get_theme_font_size("font_size")).x
	var center := Vector2((button.size.x - width - 13) * 0.5, button.size.y * 0.5)
	var color := Style.ACCENT if button.button_pressed else Color("706c85" if button.is_hovered() else "585569")
	var a := center - Vector2(8, 0)
	var b := center + Vector2(8, 0)
	button.draw_line(a, b, color, 19.0)
	for end in [a, b]:
		button.draw_circle(end, 9.5, color, true, -1, true)
	button.draw_circle(b if button.button_pressed else a, 6.5,
		Style.BASE if button.button_pressed else Style.TEXT, true, -1, true)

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
	%Rules.present(game, _parser)
	var bms := game in ["Bms", "Pms"]
	var pack := game in ["Etterna", "OsuPacks", "StepMania"]
	var direct := game == "Malody"
	if direct or pack:
		%Rating.button_pressed = false
	$Quick.configure(game)
	%Rating.visible = not pack and not direct
	%HideInstalled.visible = not direct
	$Gap.custom_minimum_size.y = 8 if $Quick.visible else 17
	%Tempo.caption = "download.peak_bpm" if bms else "BPM"
	%Length.visible = not bms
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
	$SearchRow/Query/Shortcut.visible = query.text.is_empty() and not OS.has_feature("mobile")
	%Modes.present(str(_value.keys), _busy)
	%ManiaKeys.present(_value.keys, _busy)
	%Category.present(_value.category, _busy)
	var low: float = _value.minimum
	var high: float = _value.maximum
	%Range.present("Pms" if _value.nineKeys else _game, low, high)
	$Quick.preview(low, high)
	%Maximum.placeholder_text = "%d+" % %Range.ceiling()
	%Tempo.present(_value.bpm, _busy)
	%Length.present(_value.length, _busy)
	%Notes.present(_value.notes, _busy)
	%HideInstalled.text = "download.only_installed" if _value.onlyInstalled else "download.hide_installed"
	%HideInstalled.set_pressed_no_signal(_value.hideInstalled or _value.onlyInstalled)
	_advanced = _value.extraCount > 0
	_filter_label()
	%Rating.add_theme_color_override("font_color", Style.ACCENT if _advanced else Style.SECONDARY)
	%Rating.queue_redraw()
	%Reset.disabled = _busy or not has_filters()
	%Reset.visible = has_filters() and _game != "Malody"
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

func _key(code: String) -> void:
	var selected := 0 if int(code) == _value.keys else int(code)
	_set_query(_parser.Compose(_game, query.text, selected, _value.minimum, _value.maximum))

func _category(code: String) -> void:
	if _game in ["Bms", "Pms", "StepMania"] and code == _value.category:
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
	%Search.disabled = busy
	%Rules.disabled = busy
	%Rating.disabled = busy
	%HideInstalled.disabled = busy
	_present()
