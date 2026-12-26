extends Control

signal closed(caption: String)

const FILE := "user://judgement.cfg"
const UI := preload("res://pages/song_select/palette.gd")
const Action := preload("res://pages/song_select/action.gd")
const Row := preload("res://pages/play/judgement/window_row.tscn")
const Ruler := preload("res://pages/play/judgement/ruler.gd")
const TABS := {"Neko":"Neko", "Bms":"BMS", "Osu":"osu!mania", "Malody":"Malody", "Etterna":"Etterna", "Quaver":"Quaver"}
const VERSIONS := {
	"Bms": {"Bms7":"7KEY", "Bms5":"5KEY"},
	"Osu": {"OsuStable":"stable", "OsuLazer":"lazer"},
	"Malody": {"MalodyPc":"4 PC", "MalodyV":"V", "MalodyPro":"V Pro"}
}
const RANK := ["judge.r0", "judge.r1", "judge.r2", "judge.r3", "judge.r4"]
@export var preview := false
var preferences_path := FILE
@onready var model := $Model
@onready var widths: PackedInt32Array = model.Widths()
@onready var body := $Body
var _before := ""
var _data: Dictionary = {}
var _motion := true
var _anim: Tween
var _chips := UI.panel(Color("0c0f2388"), 14)
var _pick := UI.panel(Color("ff82aa28"), 12, Color("ff82aa66"))
var _line := UI.panel(UI.PINK, 3, Color.TRANSPARENT, 0, Color("ff82aa45"), 8)
var _invalid := false

func _ready() -> void:
	if not preview and get_tree().current_scene != self:
		var prefs := ConfigFile.new()
		if prefs.load(preferences_path) == OK and prefs.has_section_key("gameplay", "rules"):
			var json: Variant = prefs.get_value("gameplay", "rules", "")
			if not json is String or not model.Restore(json):
				push_warning("Invalid judgement preferences")
	for family: String in TABS:
		_button($Body/Tabs, TABS[family], _family.bind(family))
	for box in [$Body/Tabs, $Body/Variants, $Body/Levels]:
		box.draw.connect(_draw_buttons.bind(box))
		box.sort_children.connect(box.queue_redraw)
	for i in 5:
		var row := Row.instantiate()
		$Body/Rows.add_child(row)
		row.get_node("Name").self_modulate = Ruler.COLORS[i]
		row.get_node("Early").changed.connect(_edit.bind(i, false))
		row.get_node("Late").changed.connect(_edit.bind(i, true))
	$Body/Ruler.inspected.connect(_probe)
	$Body/Follow.toggled.connect(_follow)
	$Body/Follow.accessibility_name = "judge.auto"
	$Body/Matching.tooltip_text = "judge.auto_tip"
	$Body/Od.step = 0.1
	$Body/Od.changed.connect(_od)
	$Body/OdSlider.value_changed.connect(func(value: float) -> void: _level(roundi(value)))
	$Body/Release.changed.connect(_release)
	$Body/ReleaseSlider.value_changed.connect(_release)
	$Body/Close.pressed.connect(_cancel)
	$Body/Cancel.pressed.connect(_cancel)
	$Body/Reset.pressed.connect(_reset)
	$Body/ResetAll.pressed.connect(_reset_all)
	$Body/Apply.pressed.connect(_apply)
	$Body/Link.tooltip_text = "judge.link_tip"
	$Body/Link.accessibility_name = "judge.link"
	$Body/Close.accessibility_name = "judge.cancel"
	if visible:
		preview = true
		open({"od": 9.0}, false)

func caption() -> String:
	return model.Caption()

func quick_od(value: float, automatic: bool) -> void:
	var before: String = model.SerializePreferences()
	if automatic:
		model.SetAutomatic(true)
	elif not is_finite(value) or not model.SetOd(roundi(value * 10)):
		return
	if not _save():
		model.Restore(before)
		push_warning(tr("judge.save_error"))

func for_chart(chart: Dictionary, mods: Node) -> String:
	model.SetContext(chart.get("od", -1.0), chart.get("bms_rank", -1), chart.get("source_keys", 0), mods)
	if visible:
		_sync()
	return caption()

func open(chart: Dictionary = {}, motion := true, mods: Node = null) -> void:
	_motion = motion
	for_chart(chart, mods)
	_before = model.SerializePreferences()
	show()
	$Body/Ruler.reset()
	_sync(true)
	for button in body.find_children("*", "BaseButton", true, false):
		if button.get_script() == Action:
			button.motion = motion
	if _anim:
		_anim.kill()
	body.scale = Vector2.ONE
	modulate.a = 1
	if motion:
		_anim = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_anim.tween_property(body, "scale", Vector2.ONE, 0.19).from(Vector2.ONE * 0.965)
		_anim.tween_property(self, "modulate:a", 1.0, 0.14).from(0.0)

func _button(box: Control, text: String, action: Callable) -> void:
	var b := Action.new()
	b.caption = text
	b.accessibility_name = text
	b.kind = "segment"
	b.motion = _motion
	b.font_size = 24 if box == $Body/Tabs else 20
	b.size_flags_horizontal = SIZE_EXPAND_FILL
	b.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	b.pressed.connect(action)
	box.add_child(b)

func _draw_buttons(box: Control) -> void:
	var tabs := box == $Body/Tabs
	if not tabs:
		box.draw_style_box(_chips, Rect2(Vector2.ZERO, box.size))
	for button in box.get_children():
		if not button.active:
			continue
		var r: Rect2 = button.get_rect()
		if not r.has_area():
			continue
		if tabs:
			var a := r.position.x
			var b := r.end.x
			box.draw_colored_polygon(PackedVector2Array([Vector2(a+15,0), Vector2(b+12,0),
				Vector2(b-10,r.size.y), Vector2(a-7,r.size.y)]), Color("ff82aa15"))
			box.draw_style_box(_line, Rect2(a+16, r.size.y-5, r.size.x-32, 5))
		else:
			box.draw_style_box(_pick, r.grow(-2))

func _mark(box: Control, selected: int) -> void:
	for b in box.get_children():
		b.active = b.get_index() == selected
	box.queue_redraw()

func _rebuild() -> void:
	for box in [$Body/Variants, $Body/Levels]:
		for b in box.get_children():
			box.remove_child(b)
			b.queue_free()
	var variants: Dictionary = VERSIONS.get(_data.family, {})
	for style: String in variants:
		_button($Body/Variants, variants[style], _variant.bind(style))
	$Body/Variants.visible = not variants.is_empty()
	$Body/Scoring.visible = variants.is_empty()
	if variants.is_empty():
		$Body/Scoring.text = "judge.scoring." + _data.family
	var osu: bool = _data.family == "Osu"
	for node in [$Body/Od, $Body/OdSlider]:
		node.visible = osu
	$Body/Levels.visible = not osu
	match _data.family:
		"Bms":
			for i in 5:
				_button($Body/Levels, "R%d" % i, _level.bind(i))
		"Malody":
			for i in 5:
				_button($Body/Levels, String.chr(65 + i), _level.bind(i))
		"Etterna":
			for i in range(4, 10):
				_button($Body/Levels, "J%d" % i, _level.bind(i))
		"Osu": pass
		_:
			for value in widths:
				_button($Body/Levels, "%d%%" % value, _width.bind(value))

func _sync(preset := false) -> void:
	var last: String = _data.get("family", "")
	_data = model.Summary()
	if last != _data.family:
		_rebuild()
	_invalid = false
	$Body/Preset.text = _data.label
	$Body/Description.text = "judge.desc." + _data.style
	$Body/Follow.set_pressed_no_signal(_data.automatic)
	$Body/Follow.queue_redraw()
	var match_text := tr("judge.follow" if _data.family == "Osu" and _data.source_rank < 0 else "judge.auto")
	if _data.matched_od >= 0:
		match_text = "OD " + _ms(_data.matched_od) + " ≈ " + _data.label
	elif _data.source_rank >= 0:
		match_text += "   ·   BMS R%d ≈ %s" % [_data.source_rank, _data.suggestion]
	elif _data.source_od >= 0:
		match_text += "   ·   OD " + _ms(_data.source_od)
		if _data.family != "Osu":
			match_text += " ≈ " + _data.suggestion
	else:
		match_text += "   ·   " + tr("judge.no_od")
	$Body/Matching.text = match_text
	$Body/Matching.self_modulate = Color.WHITE if _data.automatic else Color(1,1,1,0.67)
	_mark($Body/Tabs, TABS.keys().find(_data.family))
	if $Body/Variants.visible:
		_mark($Body/Variants, VERSIONS[_data.family].keys().find(_data.style))
	var selected: int = _data.level
	match _data.family:
		"Osu":
			$Body/LevelTitle.text = "judge.od"
			$Body/Od.display(_data.od, "OD")
			$Body/OdSlider.set_value_no_signal(_data.od * 10.0)
		"Bms":
			$Body/LevelTitle.text = RANK[selected]
		"Etterna":
			selected -= 4
			$Body/LevelTitle.text = "judge.justice"
		"Malody":
			$Body/LevelTitle.text = "judge.difficulty"
		_:
			selected = widths.find(_data.width_percent)
			$Body/LevelTitle.text = "judge.width"
	_mark($Body/Levels, selected)
	$Body/Release.display(_data.release, tr("judge.release"), "%")
	$Body/ReleaseSlider.set_value_no_signal(_data.release)
	if _data.grace > 0:
		$Body/HoldHint.text = tr("judge.grace") % _ms(_data.grace)
	elif _data.timed:
		$Body/HoldHint.text = tr("judge.timed") % [_ms(_data.tail_early), _ms(_data.tail_late)]
	else:
		$Body/HoldHint.text = tr("judge.keep" if _data.nr or _data.family == "Malody" else "judge.hold") % _ms(_data.tail_early)
	var symmetric := true
	for i in 5:
		var row := $Body/Rows.get_child(i)
		row.visible = i < _data.rows.size()
		if not row.visible:
			continue
		var w: Dictionary = _data.rows[i]
		row.get_node("Name").text = w.grade
		row.get_node("Early").display(w.early, w.grade + "  " + tr("judge.early"))
		row.get_node("Late").display(w.late, w.grade + "  " + tr("judge.late"), "", w.late > 0)
		if w.late > 0 and not is_equal_approx(w.early, w.late):
			symmetric = false
		var active := row.get_node("Effective") as Label
		if w.active_late == 0:
			active.text = "−" + _ms(w.active_early)
		elif is_equal_approx(w.active_early, w.active_late):
			active.text = "±" + _ms(w.active_early)
		else:
			active.text = "−%s / +%s" % [_ms(w.active_early), _ms(w.active_late)]
		active.add_theme_font_size_override("font_size", 17 if active.text.length() > 18 else 20)
		active.tooltip_text = tr("judge.breaks") if w.breaks else tr("judge.combo")
	if preset:
		$Body/Link.set_pressed_no_signal(symmetric)
		$Body/Link.queue_redraw()
	$Body/Ruler.display(_data)
	$Body/Reset.disabled = not _data.edited
	$Body/ResetAll.disabled = not _data.can_reset
	var end := tr("judge.timeout") % [_ms(_data.timeout), _data.miss]
	if _data.early_miss > _data.rows.back().active_early:
		end += "     ·     " + tr("judge.miss_band") % _ms(_data.early_miss)
	$Body/Timeout.text = end
	$Body/Status.self_modulate = Color.WHITE
	var status := "judge.tip"
	if _data.automatic and _data.source_rank >= 0:
		status = "judge.matched_bms"
	elif _data.automatic and _data.source_od >= 0 and _data.family != "Osu":
		status = "judge.matched"
	if _data.edited:
		status = "judge.edited"
	$Body/Status.text = "judge.adjusted" if _data.adjusted else status

func _ms(value: float) -> String:
	return String.num(value, 4).trim_suffix(".0")

func _probe(offset: float) -> void:
	var grade: String = model.Probe(offset)
	var color := Ruler.MISS
	for i in _data.rows.size():
		if _data.rows[i].grade == grade:
			color = Ruler.COLORS[i]
	var sign_text := "+" if offset > 0 else ""
	$Body/Readout.text = "%s%.1f ms   ·   %s" % [sign_text, offset, grade]
	$Body/Readout.add_theme_color_override("font_color", color)

func _family(family: String) -> void:
	model.SelectFamily(family)
	_sync(true)

func _variant(style: String) -> void:
	model.SelectStyle(style)
	_sync(true)

func _level(value: int) -> void:
	if model.SetLevel(value):
		_sync(true)
	else:
		_error("judge.invalid_od")

func _width(value: int) -> void:
	model.SetWidth(value)
	_sync(true)

func _follow(enabled: bool) -> void:
	model.SetAutomatic(enabled)
	_sync(true)

func _od(value: float) -> void:
	if not is_finite(value) or value < 0 or value > 10:
		_error("judge.invalid_od")
		return
	_level(roundi(value * 10))

func _release(value: float) -> void:
	if not is_finite(value) or value < 50 or value > 200 or not model.SetRelease(roundi(value)):
		_error("judge.invalid_release")
		return
	_sync()

func _edit(value: float, index: int, late: bool) -> void:
	if model.SetWindow(index, late, value, $Body/Link.button_pressed):
		_sync()
	else:
		_error("judge.invalid")

func _error(key: String) -> void:
	_invalid = key != "judge.save_error"
	$Body/Status.text = key
	$Body/Status.self_modulate = Color("ff90aa")

func _reset() -> void:
	model.ResetCurrent()
	_sync(true)

func _reset_all() -> void:
	model.ResetAll()
	$Body/Ruler.reset()
	_sync(true)
	$Body/Status.text = "judge.reset_all_done"

func _apply() -> void:
	var focus := get_viewport().gui_get_focus_owner()
	if focus and is_ancestor_of(focus):
		focus.release_focus()
	if _invalid:
		_invalid = false
		return
	if not _save():
		_error("judge.save_error")
		return
	_finish()

func _save() -> bool:
	if preview:
		return true
	var prefs := ConfigFile.new()
	prefs.set_value("gameplay", "rules", model.SerializePreferences())
	return prefs.save(preferences_path) == OK

func _cancel() -> void:
	var focus := get_viewport().gui_get_focus_owner()
	if focus and is_ancestor_of(focus):
		focus.release_focus()
	model.Restore(_before)
	_finish()

func _finish() -> void:
	hide()
	closed.emit(caption())

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not event is InputEventKey or not event.pressed or event.echo:
		return
	if event.keycode == KEY_ESCAPE:
		get_viewport().set_input_as_handled()
		_cancel()
	elif event.keycode in [KEY_PAGEUP, KEY_PAGEDOWN]:
		get_viewport().set_input_as_handled()
		var focus := get_viewport().gui_get_focus_owner()
		if focus:
			focus.release_focus()
		var current := TABS.keys().find(_data.family)
		_family(TABS.keys()[posmod(current + (1 if event.keycode == KEY_PAGEDOWN else -1), TABS.size())])
	elif event.keycode in [KEY_ENTER, KEY_KP_ENTER] and not get_viewport().gui_get_focus_owner():
		get_viewport().set_input_as_handled()
		_apply()
