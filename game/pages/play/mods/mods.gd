extends Control

signal applied(data: Dictionary)
signal scroll_changed(data: Dictionary)
const Profile := preload("res://app/shortcuts.gd")
var shortcuts := Profile.new()

const FILE := "user://mania-mods.cfg"
const GROUPS := {
	"tempo": ["HT", "DC", "DT", "NC", "WU", "WD", "AS", "MU"],
	"difficulty": ["EZ", "HR", "DA", "CL", "NF", "IG", "LG", "BG"],
	"chart": ["RD", "MR", "HO", "IN", "NR", "CS", "AD", "CN"],
	"challenge": ["FI", "HD", "CO", "FL", "SD", "PF", "AC", "NP"]
}
const Board := preload("res://pages/play/mods/board.gd")
const ModSearch := preload("res://pages/play/mods/mod_search.gd")
@export var preview := false
var _presets := preload("res://pages/play/mods/presets.gd").new()
var _items := {}
var _selected := ""
var _rate_key := ""
var _catalog := {}
var _motion := true
@onready var board: Board = $Body/Board
@onready var _buttons: Dictionary = board.buttons
@onready var _entrance := preload("res://components/panel_entrance.gd").new(self, $Body)
@onready var editor := $Body/Editor
@onready var rate: Control = editor.rate
@onready var model := $Model
@onready var search: ModSearch = $Body/Search

func _ready() -> void:
	var prefs := ConfigFile.new()
	if not preview and prefs.load(FILE) == OK:
		var value: Variant = prefs.get_value("mania", "mods", "")
		if value is String and not model.Restore(value):
			push_warning(tr("issue.settings.mods"))
	rate.changed.connect(_change_rate)
	rate.pitch_changed.connect(_pitch)
	# Only Mod names stay in English. All other controls inherit the game's locale.
	var english := TranslationServer.get_translation_object("en")
	for item in model.Catalog():
		item.display_name = String(english.get_message("mods." + item.code))
		_items[item.code] = item
		_catalog[item.key] = item
	$Body/Drills.bind(model.Drills())
	$Body/Drills.changed.connect(_change_drill)
	board.bind(GROUPS, _items)
	board.requested.connect(_toggle)
	board.inspected.connect(_hint)
	search.bind(_items)
	search.filtered.connect(_filter_mods)
	_filter_mods()
	$Body/Footer.selected.connect(_inspect)
	$Body/Presets.pressed.connect(_open_presets)
	_presets.applied.connect(_preset_applied)
	$Body/Reset.pressed.connect(_reset)
	$Body/Close.pressed.connect(_close)
	$Body/Done.pressed.connect(_close)
	editor.configured.connect(_configure)
	editor.rerolled.connect(_reroll)
	editor.visibility_changed.connect(_editor_state)
	$Body/Customize.pressed.connect(_customise)
	$Body/Tempo.pressed.connect(_speed_editor)
	search.focus_entered.connect(editor.collapse)
	_refresh()

func summary() -> Dictionary:
	return model.Summary()

func open(song := "", cover: Texture2D = null, motion := true, bpm := 0.0) -> void:
	if motion != _motion:
		_motion = motion
		for control in [$Body/Close, $Body/Tempo] + _buttons.values():
			control.motion = motion
	$Body/Jacket.texture = cover
	rate.source_bpm = bpm
	var label: Label = $Body/Song
	label.text = song
	var width := label.get_theme_font("font").get_string_size(song, HORIZONTAL_ALIGNMENT_LEFT, -1, label.get_theme_font_size("font_size")).x
	label.tooltip_text = song if width > label.size.x else ""
	show()
	if not OS.has_feature("mobile"):
		search.grab_focus()
	_entrance.play(motion)
	_refresh()
	board.reveal(motion)

func _close() -> void:
	if not visible:
		return
	$PresetSheet.close()
	var focus := get_viewport().gui_get_focus_owner()
	if focus and is_ancestor_of(focus):
		focus.release_focus()
	editor.collapse()
	hide()
	_clear_search()
	$Body/Jacket.texture = null
	_apply_selection()

func use_score(preset: String) -> void:
	if model.ApplyPreset(preset):
		_preset_applied()
		_apply_selection()
	else:
		push_warning(tr("issue.settings.mods"))

func clear_mods() -> void:
	model.ResetMods()
	_apply_selection()

func select_sv_chart(index: int) -> void:
	if model.SelectSvChart(index):
		scroll_changed.emit(summary())

func toggle_nsv() -> void:
	if model.ToggleNsv():
		# Turning off a previously saved CS also updates the global Mod selection.
		_apply_selection()
	else:
		scroll_changed.emit(summary())

func set_playback_rate(rate: float) -> void:
	model.SetPlaybackRate(rate)
	_apply_selection()

func set_exact_rate(rate: float) -> void:
	if model.SetExactRate(rate):
		_apply_selection()

func set_target_bpm(source: float, target: float) -> void:
	if model.SetTargetBpm(source, target):
		_apply_selection()

func _apply_selection() -> void:
	if not preview:
		var prefs := ConfigFile.new()
		prefs.set_value("mania", "mods", model.SerializePreferences())
		if prefs.save(FILE) != OK:
			push_warning(tr("issue.settings.save_mods"))
	applied.emit(summary())

func _open_presets() -> void:
	editor.collapse()
	_presets.open($PresetSheet, model, preview, _motion)

func _preset_applied() -> void:
	_selected = ""
	_clear_search()
	_refresh()

func _customise() -> void:
	if editor.visible:
		editor.collapse()
	else:
		editor.expand(_selected, _motion)

func _speed_editor() -> void:
	editor.expand(_rate_key, _motion)

func _editor_state() -> void:
	board.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED if editor.visible else Control.FOCUS_BEHAVIOR_INHERITED
	$Body/Customize.set_pressed_no_signal(editor.visible)
	$Body/Customize/Arrow.flip_v = editor.visible

func _back(from_keyboard := false) -> void:
	if editor.visible:
		editor.collapse()
		if from_keyboard:
			var tile: BaseButton = _buttons.get(_selected)
			if tile and tile.is_visible_in_tree():
				tile.grab_focus()
			else:
				search.grab_focus()
	else:
		_close()

func _gui_input(event: InputEvent) -> void:
	if $PresetSheet.visible:
		return
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		_back()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not event.is_pressed():
		return
	if $PresetSheet.visible:
		if shortcuts.action(event, ["nav_back"]):
			get_viewport().set_input_as_handled()
			$PresetSheet.close()
		return
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and get_viewport().gui_get_hovered_control() is BaseButton:
		return
	if event is InputEventMouseButton and shortcuts.selection_action(event) == "mods":
		get_viewport().set_input_as_handled()
		_close()
		return
	if shortcuts.action(event, ["nav_back"]) or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_XBUTTON1):
		get_viewport().set_input_as_handled()
		_back()
		return
	if not event is InputEventKey:
		return
	var focus := get_viewport().gui_get_focus_owner()
	var editing := focus is LineEdit
	if editing and focus.has_ime_text():
		return
	var code := Profile.physical(event)
	var shortcut := shortcuts.selection_action(event) == "mods"
	if code == KEY_ESCAPE:
		if not event.echo:
			_back(true)
	elif shortcut and (code >= KEY_F1 or not editing or event.alt_pressed or event.is_command_or_control_pressed()):
		if not event.echo:
			_close()
	elif editing and focus != search:
		return
	elif event.is_command_or_control_pressed() and code in [KEY_UP, KEY_DOWN]:
		_change_rate(snappedf(summary().rate + (0.05 if code == KEY_UP else -0.05), 0.05))
	elif code == KEY_TAB and event.is_command_or_control_pressed():
		return
	elif editor.visible and code == KEY_TAB and not focus:
		editor.focus_first()
	elif editor.visible:
		return
	elif code == KEY_TAB and event.shift_pressed:
		$Body/Drills.grab_focus()
	elif code == KEY_TAB:
		if not event.echo:
			search.toggle_focus()
	elif code == KEY_BACKSPACE and not editing:
		_reset()
	elif code in [KEY_LEFT, KEY_RIGHT] and focus and board.is_ancestor_of(focus):
		board.focus_group(1 if code == KEY_RIGHT else -1)
	elif code in [KEY_PAGEUP, KEY_PAGEDOWN]:
		board.focus_group(1 if code == KEY_PAGEDOWN else -1)
	elif code in [KEY_ENTER, KEY_KP_ENTER, KEY_SPACE] and (focus == search or not focus):
		if code == KEY_SPACE and editing and search.active():
			return
		if not event.echo:
			if not search.active():
				_close()
			elif search.refresh_matches():
				_toggle(_items[search.first].key)
				if not editor.visible:
					search.grab_focus()
				search.select_all()
	elif code in [KEY_UP, KEY_DOWN] and (not focus or focus == search):
		var first: String = search.first if search.active() else GROUPS.tempo[0]
		if first:
			_buttons[_items[first].key].grab_focus()
	elif not editing and event.unicode >= 33 and not event.alt_pressed and not event.is_command_or_control_pressed():
		search.grab_focus()
		search.insert_text_at_caret(String.chr(event.unicode))
		search.refresh_matches()
	else:
		return
	get_viewport().set_input_as_handled()

func _clear_search() -> void:
	search.reset()
	_filter_mods()

func _filter_mods() -> void:
	board.filter(search.active(), search.matches, search.first)
	$Body/Empty.visible = search.active() and search.matches.is_empty()
	$Body/Hint.visible = not $Body/Empty.visible
	_hint(search.first)

func _hint(code: String) -> void:
	if code.is_empty() and search.active():
		code = search.first
	elif code.is_empty() and _catalog.has(_selected):
		code = _catalog[_selected].code
	$Body/Hint/Code.visible = not code.is_empty()
	$Body/Hint/Code.text = code
	$Body/Hint/Replace.hide()
	if code:
		var tile = _buttons[_items[code].key]
		$Body/Hint/Code.modulate = tile.accent
		$Body/Hint/Description.text = "mods.desc." + code
		if not tile.replaces.is_empty():
			$Body/Hint/Replace/Names.text = tile.replaces
			$Body/Hint/Replace.show()
	elif search.active():
		$Body/Hint/Description.text = "mods.no_matches"
	else:
		var drill: String = $Body/Drills.hint()
		$Body/Hint/Description.text = drill if drill else "mods.hint"

func _change_drill(key: String) -> void:
	editor.collapse()
	_clear_search()
	_toggle(key)

func _toggle(key: String) -> void:
	model.ToggleMod(key)
	_selected = key
	_refresh()
	if key == "difficulty-adjust" and _selected == key:
		editor.expand(key, _motion)

func _inspect(key: String) -> void:
	_selected = key
	if search.active():
		_clear_search()
	_refresh()
	if editor.sections.has(key) or key == _rate_key:
		editor.expand(key, _motion)
	else:
		editor.collapse()
	if key not in _buttons:
		$Body/Drills.grab_focus()
		$Body/Drills.show_popup()

func _reset() -> void:
	editor.collapse()
	model.ResetMods()
	_selected = ""
	_refresh()

func _change_rate(value: float) -> void:
	model.SetPlaybackRate(value)
	var data := summary()
	if _rate_key != data.rate_key:
		_refresh(true)
	else:
		_stats(data)
		rate.sync(data.rate)

func _pitch(value: float) -> void:
	if _rate_key:
		model.Configure(_rate_key, "pitch", value)
		_stats(summary())

func _configure(key: String, name: String, value: float) -> void:
	model.Configure(key, name, value)
	_stats(summary())
	editor.sync(key, model.Options(key))

func _reroll(key: String) -> void:
	model.Reroll()
	editor.sync(key, model.Options(key))

func _stats(data: Dictionary) -> void:
	var unranked: bool = data.nsv or not data.drill.is_empty()
	$Body/Stats/ScoreCaption.text = "drill.unranked" if unranked else "mods.score"
	$Body/Stats/Score.visible = not unranked
	var value: float = snappedf(data.multiplier, 0.00001)
	$Body/Stats/Score.text = "×%.2f" % value if is_equal_approx(value, snappedf(value, 0.01)) else "×" + str(value)
	$Body/Tempo/Caption.text = "mods.start" if data.dynamic else "mods.rate"
	$Body/Tempo/Readout/Value.text = rate.format_value(data.rate) + "×"
	$Body/Tempo/Readout/Bpm.visible = rate.source_bpm > 0
	$Body/Tempo/Readout/Bpm.text = String.num(rate.source_bpm * data.rate, 2).trim_suffix(".0") + " BPM"

func _refresh(follow_rate := false) -> void:
	var data := summary()
	_stats(data)
	$Body/Drills.present(data.drill)
	var empty: bool = data.keys.is_empty()
	$Body/Reset.disabled = empty
	_rate_key = data.rate_key
	if follow_rate:
		# Keep the slider under the pointer when a drag crosses 1x and removes HT / DT.
		_selected = _rate_key
	elif _selected not in data.keys:
		_selected = ""
		for key: String in data.keys:
			if _catalog.has(key):
				_selected = key
	for key: String in _buttons:
		var replaced := PackedStringArray()
		for other: String in _catalog[key].conflicts:
			if other in data.keys:
				replaced.append(_buttons[other].code if other in _buttons else $Body/Drills.current_code())
		_buttons[key].set_active(key in data.keys, " + ".join(replaced))
	$Body/Footer.display(data.keys, _selected, _buttons, $Body/Drills.current_code())
	_hint("")
	var settings := {}
	for key: String in data.keys:
		if key in _buttons:
			var options: Array = model.Options(key)
			if not options.is_empty():
				settings[key] = options
	editor.display(data, settings, _buttons)
