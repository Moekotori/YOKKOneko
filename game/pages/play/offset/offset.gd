extends Control
## Keep edits local until Apply. Changes target the difficulty shown when opened.

signal dismissed

const Ruler := preload("res://pages/play/offset/ruler.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const Tuning := preload("res://app/play_tuning.gd")
const TABS := ["song", "global", "visual"]
@onready var _tabs := {"song": %Song, "global": %Global, "visual": %Visual}
var _base: Dictionary
var _draft: Dictionary
var _key := "song"
var _settings: Tuning
var _chart: Dictionary
var _suggestion: Variant
var _paused := false
var _motion := false
@onready var _entrance := preload("res://components/panel_entrance.gd").new(self, $Body)

func _ready() -> void:
	for key: String in TABS:
		_tabs[key].pressed.connect(_switch_tab.bind(key))
	%Editor.adjusted.connect(_adjust)
	%Editor.validity_changed.connect(_validity)
	%Reset.pressed.connect(_replace.bind(0))
	%Undo.pressed.connect(func() -> void: _replace(_base[_key]))
	%Suggest.pressed.connect(func() -> void: _replace(_suggestion))
	%Stable.toggled.connect(func(on: bool) -> void:
		_draft.stable = int(on)
		_refresh()
	)
	%Apply.pressed.connect(_apply)
	%Close.pressed.connect(_back)
	%Cancel.pressed.connect(close)
	%Measure.pressed.connect(_measure)
	%Measurement.back.connect(_return_to_editor)
	%Measurement.unavailable.connect(func(reason: String) -> void:
		_return_to_editor()
		%How.display(reason)
		%How.add_theme_color_override("font_color", Color("b32656"))
	)
	%Measurement.adopt.connect(_adopt)
	%Measurement.pulse.connect(func(i: int) -> void:
		if _motion:
			$Body.pulse(i)
	)
	set_process_input(false)
	if visible:
		open(Tuning.new(false), {"identity": "sample", "title": "Blue Signal", "version": "4K · Pulse"}, false)

func configure_audio(audio: Node, output: Dictionary, profile: RefCounted, preview: Node = null) -> void:
	%Measurement.configure_audio(audio, output, profile, preview)

func open(settings: Tuning, chart: Dictionary, motion: bool,
		paused := false, suggestion: Variant = null) -> void:
	_settings = settings
	_measure_hint()
	_chart = chart
	_base = settings.offsets(chart)
	_draft = _base.duplicate()
	_paused = paused
	_motion = motion
	_suggestion = suggestion
	var scoped := not str(chart.get("identity", "")).is_empty()
	%Song.visible = scoped
	%Stable.visible = scoped and chart.get("stable_ms", 0) != 0
	if %Stable.visible:
		%Stable.set_pressed_no_signal(bool(_base.stable))
	%Status.hide()
	%Keys.show()
	%Manual.show()
	%Apply.disabled = false
	_edit("song" if scoped else "global")
	show()
	set_process_input(true)
	%Editor.ruler.grab_focus()
	_entrance.play(motion)

func _measure_hint() -> void:
	%How.remove_theme_color_override("font_color")
	%How.display("offset.intro", [%Measurement.count_in(), %Measurement.beats()])

func _notification(what: int) -> void:
	if what != NOTIFICATION_TRANSLATION_CHANGED or not is_node_ready() or not _settings or _draft.is_empty():
		return
	_show_chart()
	_refresh()

func _measure() -> void:
	if not _can_leave_field():
		return
	PageTurn.dissolve(self, _motion)
	_measure_hint()
	%Manual.hide()
	%Measurement.begin(_draft.global, bool(_settings.value("raw")), _motion)

func _return_to_editor() -> void:
	PageTurn.dissolve(self, _motion)
	%Measurement.hide()
	%Manual.show()
	%Editor.ruler.grab_focus()

func _adopt(ms: int) -> void:
	_return_to_editor()
	_draft.global = ms
	_edit("global")
	%Keys.text = "offset.adopted"

func _back() -> void:
	if %Measurement.visible:
		%Measurement.cancel()
	else:
		close()

func _can_leave_field() -> bool:
	%Editor.commit()
	if not %Apply.disabled:
		return true
	%Editor.entry.grab_focus()
	return false

func _switch_tab(key: String) -> void:
	if not _can_leave_field():
		for id: String in TABS:
			_tabs[id].set_pressed_no_signal(_key == id)
		return
	_edit(key)
	%Editor.ruler.grab_focus()

func _edit(key: String) -> void:
	var animate := _motion and key != _key and visible
	_key = key
	for id: String in TABS:
		_tabs[id].set_pressed_no_signal(key == id)
	%Editor.edit(_draft[key], Tuning.LIMITS[key], key == "visual")
	$Body.select(TABS.find(key) - int(not %Song.visible), 3 if %Song.visible else 2, animate)
	_show_chart()
	%Keys.text = "offset.resume" if _paused else "offset.keys"
	_refresh()

func _show_chart() -> void:
	if %Stable.visible:
		%Stable.text = tr("studio.stable") % _chart.stable_ms
	if _key == "song":
		var layout: String = _chart.get("layout", "%dK" % _chart.keys if _chart.has("keys") else "")
		var version: String = (layout + " · " if layout else "") + _chart.get("version", "")
		%Chart.text = "%s   /   %s" % [_chart.get("title", ""), version]
	else:
		%Chart.text = tr("offset.scope." + _key)
	%Chart.tooltip_text = %Chart.text

func _replace(ms: int) -> void:
	_draft[_key] = ms
	_edit(_key)
	%Editor.ruler.grab_focus()

func _adjust(ms: int) -> void:
	_draft[_key] = ms
	%Keys.text = "offset.resume" if _paused else "offset.keys"
	_refresh()

func _signed(ms: int) -> String:
	return ("%+d" % ms if ms else "0") + " ms"

func _refresh() -> void:
	for key: String in TABS:
		_tabs[key].text = "%s   %s" % [tr("offset." + key), _signed(_draft[key])]
		_tabs[key].tooltip_text = tr("offset.scope." + key)
	var total := _settings.total_offset(_chart, _draft)
	%Total.text = _signed(total)
	%Total.add_theme_color_override("font_color", Ruler.tone(total))
	%Undo.disabled = _draft[_key] == _base[_key] and not %Apply.disabled
	%Reset.disabled = _draft[_key] == 0 and not %Apply.disabled
	%Suggest.visible = _key == "song" and _suggestion is int and _draft.global == _base.global and _draft.stable == _base.stable
	if %Suggest.visible:
		%Suggest.text = tr("offset.suggest") % _suggestion
		%Suggest.disabled = _draft.song == _suggestion

func _validity(valid: bool) -> void:
	%Apply.disabled = not valid
	%Status.visible = not valid
	%Keys.visible = valid
	if not valid:
		%Reset.disabled = false
		%Undo.disabled = false
		var limits: Array = Tuning.LIMITS[_key]
		%Status.display("offset.invalid", [limits[0], limits[1]])

func _apply() -> void:
	%Editor.commit()
	if %Apply.disabled:
		%Editor.entry.grab_focus()
		return
	var changes := {}
	for key: String in _draft:
		if _draft[key] != _base[key]:
			changes[key] = _draft[key]
	if not changes.is_empty() and _settings.write(changes, _chart.get("identity", "")) != OK:
		%Keys.hide()
		%Status.display("studio.save_error")
		%Status.show()
		return
	close()

func close() -> void:
	if not visible:
		return
	hide()
	set_process_input(false)
	_settings = null
	_chart = {}
	dismissed.emit()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not event.is_pressed():
		return
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_XBUTTON1:
		get_viewport().set_input_as_handled()
		_back()
		return
	if %Measurement.visible:
		if event is InputEventKey and %Measurement.handle(event):
			get_viewport().set_input_as_handled()
		return
	if %Editor.handle(event):
		get_viewport().set_input_as_handled()
		return
	if not event is InputEventKey or event.echo:
		return
	match event.keycode:
		KEY_ESCAPE:
			close()
		KEY_ENTER, KEY_KP_ENTER:
			var focus := get_viewport().gui_get_focus_owner()
			if focus is BaseButton and focus.has_focus(true):
				return
			_apply()
		KEY_PAGEUP, KEY_PAGEDOWN:
			var keys := TABS.duplicate()
			if not %Song.visible:
				keys.erase("song")
			var step := 1 if event.keycode == KEY_PAGEDOWN else -1
			_switch_tab(keys[posmod(keys.find(_key) + step, keys.size())])
		_:
			return
	get_viewport().set_input_as_handled()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		_back()
