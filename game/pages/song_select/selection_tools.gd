extends RefCounted

signal like_requested
signal autoplay_requested
signal practice_requested
signal overview_requested
signal goals_requested
signal sections_requested
signal rotation_requested
signal pattern_requested(label: String)
signal ranges_requested(query: String)
signal score_order_requested(recent: bool)
signal edit_requested(index: int)
signal watch_requested(id: String)
signal collection_changed
signal sv_changed

const SV_CHOICES := {-1: "select.sv_auto", 1: "select.sv_yes", 0: "select.sv_no"}
const VISUAL_CHOICES := {-1: "select.media_any", 1: "select.media_yes", 0: "select.media_no"}
const VISUAL_FIELDS := {"storyboard": "select.filter_storyboard", "video": "select.filter_video"}
const PatternNames := preload("res://components/difficulty/pattern_names.gd")
const Ranges := preload("res://pages/song_select/skill_ranges.tscn")
const UI := preload("res://pages/song_select/palette.gd")

var _sheet: Control
var _catalog: Node
var _index: int
var _motion: bool
var _changed := false

func bind(sheet: Control) -> void:
	_sheet = sheet
	sheet.dismissed.connect(_dismissed)

func _dismissed() -> void:
	if _changed:
		_changed = false
		collection_changed.emit()

func options(catalog: Node, chart: Dictionary, liked: bool, motion: bool, can_edit: bool,
		score_order := "", query := "") -> void:
	_catalog = catalog
	_index = chart.index
	_motion = motion
	var can_mark := _catalog.has_method("SetSvOverride")
	var height := (560 if can_edit else 480) + (72 if can_mark else 0)
	if score_order:
		height += 72
	var patterns := _catalog.has_method("WithPattern")
	if catalog.has_method("VisualFilter"):
		height += 128
	_sheet.present("select.options", "", Vector2(770, height + (144 if patterns else 0)), motion)
	_sheet.label(_sheet.row(), "%s   ·   %s" % [chart.title, chart.version])
	if catalog.has_method("ReadSkillRanges"):
		var training: HBoxContainer = _sheet.row()
		if chart.get("keys", 0) in [4, 7]:
			var sections: Button = _sheet.button(training, "sections.title", _choose.bind(sections_requested))
			sections.size_flags_horizontal = Control.SIZE_EXPAND_FILL
			sections.tooltip_text = "Ctrl+J"
		var goals: Button = _sheet.button(training, "goals.title", _choose.bind(goals_requested))
		goals.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		goals.tooltip_text = "Ctrl+G"
	_sheet.button(_sheet.items, "select.unfavourite" if liked else "select.favourite", _choose.bind(like_requested))
	if _catalog.has_method("LocalCollections"):
		_sheet.button(_sheet.items, "select.manage_collections", _collections)
	if can_mark:
		var row: HBoxContainer = _sheet.row()
		_sheet.label(row, "select.sv_label")
		var current: int = chart.get("sv_override", -1)
		for choice: int in SV_CHOICES:
			var button: Button = _sheet.button(row, SV_CHOICES[choice], _mark_sv.bind(choice), choice == current)
			button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
			button.toggle_mode = true
			button.button_pressed = choice == current
	if score_order:
		var order_row: HBoxContainer = _sheet.row()
		_sheet.label(order_row, "select.scores")
		for caption in ["select.by_score", "select.by_time"]:
			var button: Button = _sheet.button(order_row, caption, _order_scores.bind(caption == "select.by_time"), caption == score_order)
			button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_visual_filters(catalog, query)
	if patterns:
		var study: HBoxContainer = _sheet.row()
		var patterns_button: Button = _sheet.button(study, "patterns.filter",
			patterns_menu.bind(catalog, query, chart.get("keys", 0), motion))
		patterns_button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		var overview: Button = _sheet.button(study, "overview.title", _choose.bind(overview_requested))
		overview.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		_sheet.button(_sheet.items, "rotation.start", _choose.bind(rotation_requested))
	_sheet.button(_sheet.items, "select.practice", _choose.bind(practice_requested))
	if can_edit:
		_sheet.button(_sheet.items, "edit.selected", _edit)
	_sheet.button(_sheet.items, "select.autoplay", _choose.bind(autoplay_requested), true)

func _visual_filters(catalog: Node, query: String) -> void:
	if not catalog.has_method("VisualFilter"):
		return
	for field: String in VISUAL_FIELDS:
		var current: int = catalog.VisualFilter(query, field)
		var row: HBoxContainer = _sheet.row()
		row.name = field
		_sheet.label(row, VISUAL_FIELDS[field], UI.LIGHT, 20)
		for state: int in VISUAL_CHOICES:
			var choose := _apply_visual.bind(catalog, query, field, state)
			var button: Button = _sheet.button(row, VISUAL_CHOICES[state], choose, state == current)
			button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
			button.toggle_mode = true
			button.button_pressed = state == current

func _apply_visual(catalog: Node, query: String, field: String, state: int) -> void:
	_filter_ranges(catalog.WithVisualFilter(query, field, state))

func patterns_menu(catalog: Node, query: String, keys: int, motion: bool, empty := false) -> void:
	var advanced := catalog.has_method("ReadSkillRanges")
	_sheet.present("select.options" if empty else "patterns.filter", "select.empty" if empty else "patterns.hint",
			Vector2(1120, 890) if advanced else Vector2(760, 550), motion)
	var form := Ranges.instantiate() if advanced else null
	if empty:
		_sheet.action("goals.title", _choose.bind(goals_requested))
		_visual_filters(catalog, query)
	for group in [["Stream", "Chordstream" if keys == 7 else "Jumpstream", "Bracketing" if keys == 7 else "Handstream"],
			["Jack", "Chordjack", "Technical"], ["Stamina", "LN"]]:
		var line: HBoxContainer = _sheet.row()
		for label: String in group:
			var choose: Callable = form.apply.bind(label) if advanced else _filter_pattern.bind(label)
			var button: Button = _sheet.button(line, PatternNames.key(label), choose)
			button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	if advanced:
		_sheet.items.add_child(form)
		form.present(_sheet, catalog, query, keys)
		form.submitted.connect(_filter_ranges)
	_sheet.action("patterns.clear", form.apply.bind("") if advanced else _filter_pattern.bind(""))

func _filter_ranges(query: String) -> void:
	_sheet.close()
	ranges_requested.emit(query)

func _filter_pattern(label: String) -> void:
	_sheet.close()
	pattern_requested.emit(label)

func _order_scores(recent: bool) -> void:
	_sheet.close()
	score_order_requested.emit(recent)

func _mark_sv(state: int) -> void:
	_catalog.SetSvOverride(_index, state)
	_sheet.close()
	sv_changed.emit()

func _edit() -> void:
	_sheet.close()
	edit_requested.emit(_index)

func _choose(intent: Signal) -> void:
	_sheet.close()
	intent.emit()

func _collections() -> void:
	_sheet.present("select.manage_collections", "select.local_hint", Vector2(850, 590), _motion)
	var entries: Dictionary = _catalog.LocalCollections(_index)
	var create: HBoxContainer = _sheet.row()
	var name := _input(create, "")
	_sheet.button(create, "select.create_add", _save.bind("", name), true)
	for key: String in entries:
		var line: HBoxContainer = _sheet.row()
		var edit := _input(line, key)
		_sheet.button(line, "select.remove_map" if entries[key] else "select.add_map", _change.bind(key, key), entries[key])
		_sheet.button(line, "select.rename_list", _save.bind(key, edit))
		_sheet.button(line, "select.delete_list", _confirm_delete.bind(key))

func _input(parent: Control, value: String) -> LineEdit:
	var edit := LineEdit.new()
	edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	edit.placeholder_text = "select.list_name"
	edit.max_length = 128
	edit.text = value
	parent.add_child(edit)
	edit.text_submitted.connect(func(_s: String) -> void: _save(value, edit))
	return edit

func _save(key: String, edit: LineEdit) -> void:
	var name := edit.text.strip_edges()
	if name.is_empty() or name == key:
		_sheet.status("select.invalid_list")
		return
	_change(key, name)

func _confirm_delete(key: String) -> void:
	_sheet.present("select.delete_list", "", Vector2(620, 300), _motion)
	_sheet.label(_sheet.row(), key)
	_sheet.action("select.cancel_list", _collections)
	_sheet.action("select.delete_list", _change.bind(key, ""))

func _change(key: String, name: String) -> void:
	if not _catalog.EditCollection(_index, key, name):
		_sheet.status("select.invalid_list")
		return
	_changed = true
	_collections()

func score(row: Dictionary, title: String, motion: bool) -> void:
	_sheet.present("select.score_details", "", Vector2(690, 540), motion)
	_sheet.label(_sheet.row(), title)
	var local: int = row.played + Time.get_time_zone_from_system().bias * 60
	_sheet.label(_sheet.row(), Time.get_datetime_string_from_unix_time(local, true))
	_sheet.label(_sheet.row(), "%s     %d     %.2f%%     %d×" % [row.grade, row.score, row.accuracy, row.combo])
	var rating := UI.score_rating(row)
	_sheet.label(_sheet.row(), "%s   %s%s    ·    %s" % [row.get("star_system", ""), UI.rating_text(rating),
		" ★" if rating.unit == "star" else "", row.get("judgement", "Neko")])
	if row.mods:
		_sheet.label(_sheet.row(), row.mods)
	if row.get("replay", ""):
		_sheet.action("studio.watch", _watch.bind(row.replay), true)

func _watch(id: String) -> void:
	_sheet.close()
	watch_requested.emit(id)
