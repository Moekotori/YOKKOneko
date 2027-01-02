extends Control

signal closed(caption: String)

const FILE := "user://judgement.cfg"
const UI := preload("res://pages/song_select/palette.gd")
const Action := preload("res://pages/play/judgement/rule_button.gd")
const Row := preload("res://pages/play/judgement/window_row.tscn")
const Ruler := preload("res://pages/play/judgement/ruler.gd")
const TABS := {"Neko":"YOKKO", "Bms":"BMS", "Osu":"osu!mania", "Malody":"Malody", "Etterna":"Etterna", "StepMania":"StepMania", "Quaver":"Quaver", "Ez2Ac":"EZ2AC", "O2Jam":"O2Jam"}
const VERSIONS := {
	"Bms": {"Bms7":"7KEY", "Bms5":"5KEY", "BmsAuto":"AUTO"},
	"Osu": {"OsuStable":"stable", "OsuScoreV2":"ScoreV2", "OsuLazer":"lazer"},
	"Malody": {"MalodyPc":"4 PC", "MalodyV":"V", "MalodyPro":"V Pro"},
	"O2Jam": {"O2JamEasy":"Easy", "O2Jam":"Normal", "O2JamHard":"Hard"}
}
@export var preview := false
var preferences_path := FILE
var shared_model: Node
@onready var model := shared_model if shared_model else $Model
@onready var body := $Body
var _before := ""
var _data: Dictionary = {}
var _motion := true
@onready var _entrance := preload("res://components/panel_entrance.gd").new(self, body)
var _chips := UI.panel(Color("161618"), 6)

func _ready() -> void:
	if not shared_model and not preview and get_tree().current_scene != self:
		var prefs := ConfigFile.new()
		if prefs.load(preferences_path) == OK and prefs.has_section_key("gameplay", "rules"):
			var json: Variant = prefs.get_value("gameplay", "rules", "")
			if not json is String or not model.Restore(json):
				push_warning(tr("issue.settings.judgement"))
	model.ContextChanged.connect(_context_changed)
	for family: String in TABS:
		_button($Body/Tabs, TABS[family], _family.bind(family))
	for box in [$Body/Variants, $Body/Levels]:
		box.draw.connect(_draw_well.bind(box))
	for i in 5:
		var row := Row.instantiate()
		$Body/Rows.add_child(row)
	$Body/Od/Slider.value_changed.connect(_od)
	$Body/Reset.pressed.connect(_reset_level)
	$Body/Ruler.inspected.connect(_probe)
	$Body/Tails.toggled.connect(_tails)
	$Body/MineOptions/Mines.toggled.connect(_mines)
	$Body/PauseOptions/NoPause.toggled.connect(_no_pause)
	$Body/PauseOptions/NoPause.accessibility_name = "No Pause"
	$Body/Tails.accessibility_name = "judge.tails"
	$Body/MineOptions/Mines.accessibility_name = "judge.mines"
	$Body/Close.pressed.connect(_cancel)
	$Body/Cancel.pressed.connect(_cancel)
	$Body/Apply.pressed.connect(_apply)
	$Body/Close.accessibility_name = "judge.cancel"
	if visible:
		preview = true
		open({"od": 9.0}, false)

func caption() -> String:
	return model.Caption()

func quick_od(value: float, automatic: bool) -> void:
	var before: String = model.SerializePreferences()
	if automatic:
		model.ClearOd()
	elif not is_finite(value) or not model.SetOd(roundi(value * 10)):
		return
	if not _save():
		model.Restore(before)
		push_warning(tr("judge.save_error"))

func for_chart(chart: Dictionary, mods: Node) -> String:
	model.SetContext(chart.get("od", -1.0), chart.get("bms_rank", -2), chart.get("source_keys", 0),
		mods, chart.get("bpm", 120.0), chart.get("bms_percent", -1), chart.get("format", "") == "O2Jam")
	return caption()

func _context_changed() -> void:
	if visible:
		_sync()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and visible and not _data.is_empty():
		_translate()

func open(chart: Dictionary = {}, motion := true, mods: Node = null) -> void:
	for_chart(chart, mods)
	open_current(motion)

func open_current(motion: bool) -> void:
	_motion = motion
	_before = model.SerializePreferences()
	show()
	$Body/Ruler.reset()
	_sync()
	for button in body.find_children("*", "BaseButton", true, false):
		if button.get_script() == Action:
			button.motion = motion
	_entrance.play(motion)

func _button(box: Control, text: String, action: Callable) -> void:
	var b := Action.new()
	b.caption = text
	b.accessibility_name = text
	b.kind = "tab" if box == $Body/Tabs else "choice"
	b.motion = _motion
	b.font_size = 18
	if box == $Body/Tabs:
		b.custom_minimum_size.x = Action.TYPE.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, b.font_size).x + 12
	b.size_flags_horizontal = SIZE_EXPAND_FILL
	b.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	b.pressed.connect(action)
	box.add_child(b)

func _draw_well(box: Control) -> void:
	box.draw_style_box(_chips, Rect2(Vector2.ZERO, box.size))

func _mark(box: Control, selected: int) -> void:
	for b in box.get_children():
		b.active = b.get_index() == selected

func _rebuild() -> void:
	for box in [$Body/Variants, $Body/Levels]:
		for b in box.get_children():
			box.remove_child(b)
			b.queue_free()
	for level: Dictionary in _data.levels:
		_button($Body/Levels, level.label, _level.bind(level.value))
	$Body/Levels.visible = not _data.levels.is_empty()
	$Body/Od.visible = _data.family == "Osu"
	$Body/Reset.visible = $Body/Od.visible or $Body/Levels.visible
	$Body/Ruler.offset_top = 218 if $Body/Reset.visible else 154
	var variants: Dictionary = VERSIONS.get(_data.family, {})
	for style: String in variants:
		_button($Body/Variants, variants[style], _variant.bind(style))
	$Body/Variants.visible = not variants.is_empty()
	$Body/Scoring.visible = variants.is_empty()
	if variants.is_empty():
		$Body/Scoring.text = "judge.scoring." + _data.family

func _sync() -> void:
	var last: String = _data.get("family", "")
	_data = model.Summary()
	if last != _data.family:
		_rebuild()
	match _data.family:
		"Bms": $Body/Preset.text = "beatoraja 5K" if _data.style == "Bms5" else "beatoraja 7K"
		"Ez2Ac": $Body/Preset.text = _data.label
		_: $Body/Preset.text = TABS[_data.family]
	$Body/Reset.disabled = _data.automatic
	if $Body/Od.visible:
		$Body/Od/Slider.set_value_no_signal(_data.od)
		$Body/Od/Value.text = Ruler.ms(_data.od)
	elif $Body/Levels.visible:
		_mark($Body/Levels, _data.levels.find_custom(func(level: Dictionary) -> bool:
			return level.label == _data.difficulty))
	if _data.family == "O2Jam":
		if _data.o2_grid:
			$Body/Description.text = "judge.desc.O2Grid" if _data.pills else "judge.desc.O2GridOverride"
		else:
			$Body/Description.text = "judge.desc.O2Jam" if _data.pills else "judge.desc.O2Override"
	else:
		$Body/Description.text = "judge.desc." + _data.style
	$Body/Tabs.select(TABS.keys().find(_data.family))
	if $Body/Variants.visible:
		_mark($Body/Variants, VERSIONS[_data.family].keys().find("BmsAuto" if _data.auto_keys else _data.style))
	$Body/Tails.visible = _data.tail_toggle
	$Body/TailLabel.text = "judge.tails" if _data.tail_toggle else "judge.hold_combo"
	$Body/Tails.sync(_data.judge_tails)
	$Body/MineOptions.visible = _data.mine_toggle
	$Body/HoldHint.offset_bottom = 516 if _data.mine_toggle else 558
	$Body/PauseOptions.position.y = 646 if _data.mine_toggle else 566
	$Body/PauseOptions/NoPause.sync(_data.no_pause)
	$Body/MineOptions/Mines.sync(_data.mines_enabled)
	$Body/Ruler.display(_data)
	_translate()
	$Body/Status.self_modulate = Color.WHITE
	$Body/Status.text = "judge.adjusted" if _data.adjusted else "judge.tip"

func _translate() -> void:
	$Body/Matching.text = _matching()
	if not _data.tail_toggle:
		$Body/HoldHint.text = "judge.hold." + _data.style
	elif _data.grace > 0:
		$Body/HoldHint.text = tr("judge.grace") % Ruler.ms(_data.grace)
	elif _data.timed:
		$Body/HoldHint.text = tr("judge.timed") % [Ruler.ms(_data.tail_early), Ruler.ms(_data.tail_late)]
	else:
		$Body/HoldHint.text = tr("judge.keep" if _data.nr or _data.family == "Malody" else "judge.hold") % Ruler.ms(_data.tail_early)
	for i in 5:
		var row := $Body/Rows.get_child(i)
		row.visible = i < _data.rows.size()
		if row.visible:
			row.display(_data.rows[i], $Body/Ruler.limit, Ruler.COLORS[i])
	var end := tr("judge.timeout") % [Ruler.ms(_data.timeout), _data.miss]
	if _data.early_miss > _data.rows.back().active_early:
		end += "     ·     " + tr("judge.miss_band") % [Ruler.ms(_data.early_miss), _data.miss]
	$Body/Timeout.text = end

func _matching() -> String:
	if _data.family == "O2Jam":
		return tr("judge.by_bpm") % Ruler.ms(_data.bpm)
	if _data.fixed_timing:
		return tr("judge.fixed_timing")
	if not _data.automatic:
		return tr("judge.pinned") % _data.difficulty
	if _data.native_rank:
		return tr("judge.follow_rank")
	if _data.source_rank >= 0:
		return "BMS R%d  ≈  %s" % [_data.source_rank, _data.difficulty]
	if _data.source_od < 0:
		return tr("judge.no_od")
	if _data.family == "Osu":
		return tr("judge.follow")
	return "OD %s  ≈  %s" % [Ruler.ms(_data.source_od), _data.difficulty]

func _probe(offset: float) -> void:
	var grade: String = model.Probe(offset)
	var color := Ruler.MISS
	for i in _data.rows.size():
		var selected: bool = _data.rows[i].grade == grade
		$Body/Rows.get_child(i).highlight(selected)
		if selected:
			color = Ruler.COLORS[i]
	$Body/Ruler.show_grade(grade, color)

func _family(family: String) -> void:
	model.SelectFamily(family)
	_sync()

func _variant(style: String) -> void:
	model.SelectStyle(style)
	_sync()

func _tails(enabled: bool) -> void:
	model.SetJudgeTails(enabled)
	_sync()

func _mines(enabled: bool) -> void:
	model.SetMinesEnabled(enabled)
	_sync()

func _no_pause(enabled: bool) -> void:
	model.SetNoPause(enabled)
	_sync()

func _od(value: float) -> void:
	if model.SetOd(roundi(value * 10)):
		_sync()

func _level(value: int) -> void:
	if model.SetLevel(value):
		_sync()

func _reset_level() -> void:
	model.ClearOd()
	_sync()

func _apply() -> void:
	if not _save():
		$Body/Status.text = "judge.save_error"
		$Body/Status.self_modulate = Color("ff90aa")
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
