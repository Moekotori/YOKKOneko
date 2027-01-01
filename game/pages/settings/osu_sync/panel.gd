extends ColorRect
signal closed(mount: String)

const Profile := preload("res://app/osu_profile.gd")
const Issues := preload("res://components/issue_text.gd")
const Choice := preload("res://pages/settings/osu_sync/choice.tscn")
const FIELDS := ["library", "lanes", "actions", "catalog", "skin", "speed", "visuals", "mix", "offset"]
@onready var _entrance := preload("res://components/panel_entrance.gd").new(self, $Card)
const Reveal := preload("res://components/motion/reveal.gd")
var _actions_in: Reveal
var _model: Node
var _profile := {}
var _paths := PackedStringArray()
var _rows := {}
var _reading := false
var _applying := false
var _mount := ""

func _ready() -> void:
	for id: String in FIELDS:
		var row := Choice.instantiate()
		%Rows.add_child(row)
		_rows[id] = row
		row.get_node("Toggle").text = "sync." + id
		row.get_node("Toggle").toggled.connect(_buttons.unbind(1))
		if id == "actions":
			row.get_node("Expand").toggled.connect(_expand_actions)
			%Rows.add_child(preload("res://pages/settings/osu_sync/actions.tscn").instantiate())
			_actions_in = Reveal.new(%Rows.get_node("ActionList"))
	%Path.item_selected.connect(func(i: int): choose_source(_paths[i]))
	%Browse.pressed.connect(func(): $File.popup_centered())
	$File.file_selected.connect(choose_source)
	$File.dir_selected.connect(choose_source)
	%Refresh.pressed.connect(_discover)
	%Close.pressed.connect(_close)
	%Cancel.pressed.connect(_close)
	%Apply.pressed.connect(_apply)
	%Stop.pressed.connect(_stop)
	%Automatic.toggled.connect(_buttons.unbind(1))
	_disable_rows()
	if get_tree().current_scene == self:
		open(null)

func open(model: Node, motion := true) -> void:
	_model = model
	show()
	_entrance.play(motion)
	if not _model:
		_status(tr("settings.unavailable"))
		%Browse.disabled = true
		%Refresh.disabled = true
		_buttons()
		return
	_model.edit(true)
	_model.source.Found.connect(_found)
	_model.source.Inspected.connect(_inspected)
	_model.completed.connect(_completed)
	%Stop.visible = _model.automatic
	%Automatic.sync(_model.automatic if _model.file else true)
	_discover()

func _disable_rows() -> void:
	_rows.actions.get_node("Expand").button_pressed = false
	_rows.actions.get_node("Expand").hide()
	for row: Control in _rows.values():
		row.get_node("Toggle").disabled = true
		row.get_node("Toggle").sync(false)
		row.get_node("Detail").text = "—"
	_profile = {}

func _discover() -> void:
	if _applying:
		return
	_reading = true
	_disable_rows()
	_buttons()
	_status(tr("library.osu.searching"))
	var preferred: String = _paths[%Path.selected] if %Path.selected >= 0 else _model.preferred()
	_model.source.Discover(preferred)

func _found(items: Array, problem: String) -> void:
	_reading = false
	_paths.clear()
	%Path.clear()
	for item: Dictionary in items:
		_add_source(item)
	if problem or not items:
		_status(Issues.render(problem) if problem else tr("sync.guide_path"), true)
		_buttons()
		return
	# A disconnected profile must never silently switch the automatic link.
	if _model.file and _model.file not in _paths:
		%Path.select(-1)
		_status(tr("sync.disconnected"), true)
		_buttons()
		return
	choose_source(_paths[0])

func _add_source(item: Dictionary) -> void:
	if item.file not in _paths:
		_paths.append(item.file)
		%Path.add_item("%s     ·     %s" % [item.client, item.file])

func choose_source(path: String) -> void:
	if not _model or _applying:
		return
	_reading = true
	_disable_rows()
	_buttons()
	_status(tr("keys.loading"))
	_model.source.Inspect(path, true, true)

func _inspected(data: Dictionary, problem: String) -> void:
	_reading = false
	if problem:
		_status(Issues.render(problem), true)
		_buttons()
		return
	_profile = data
	_add_source(data)
	%Path.select(_paths.find(data.file))
	%Path.tooltip_text = data.file
	$File.current_dir = data.file.get_base_dir()
	var snapshot := Profile.groups(data)
	var saved: bool = _model.file == data.file
	for id: String in FIELDS:
		var row: Control = _rows[id]
		var toggle: CheckButton = row.get_node("Toggle")
		var detail: Label = row.get_node("Detail")
		var available: bool = bool(snapshot.get(id, false)) if id == "speed" else not snapshot.get(id, {}).is_empty()
		var enabled: bool = id in _model.selected if saved else id not in ["mix", "offset"]
		if id == "library":
			available = data.mount != "" and not data.mounted
			enabled = not saved or data.mounted
			detail.text = tr("sync.mounted") if data.mounted else (tr("sync.mount") if available else tr("sync.missing"))
		elif id == "catalog":
			available = not data.catalog_error
			detail.text = Issues.render(data.catalog_error) if data.catalog_error else tr("sync.catalog_hint") % data.catalog.size()
		elif available:
			detail.text = _detail(id, snapshot[id])
			if id == "actions":
				row.get_node("Expand").show()
				%Rows.get_node("ActionList").populate(snapshot.actions)
		else:
			detail.text = tr("sync.no_skin" if id == "skin" else "sync.missing")
			# A player using the default skin can still follow future switches.
			if id == "skin" and not data.skin_error:
				available = true
		detail.tooltip_text = detail.text
		toggle.disabled = not available
		toggle.sync(enabled and (available or (id == "library" and data.mounted)))
	if saved and not data.catalog_error and _model.catalog_report and _model.catalog_report.errors:
		_catalog_result(_model.catalog_report)
	var warning: String = data.skin_error
	if not warning and saved:
		warning = _model.last_problem
	_status(Issues.render(warning) if warning else tr("sync.ready"), warning != "")
	_buttons()
	%Apply.grab_focus()

func _detail(id: String, value: Variant) -> String:
	match id:
		"actions":
			var count := 0
			for codes: Array in value.values():
				count += codes.size()
			return tr("sync.action_count") % count
		"skin": return value.name
		"speed": return "osu!mania    %s" % str(value)
		"offset": return tr("sync.offset_hint") % int(value.global)
	var lines := PackedStringArray()
	for key: String in value:
		if id == "lanes":
			if ":" in key:
				continue
			var names := PackedStringArray()
			for i in value[key].size():
				var codes := [value[key][i]]
				codes.append_array(value.get(Profile.Keys.Slots.extra_id(key, i), []))
				names.append(Profile.Keys.caption_list(codes).replace(" / ", "/") if codes[0] else "?")
			var caption: String = key if key.ends_with("K") else tr("keys." + key)
			lines.append(caption + "  " + "  ".join(names))
		else:
			var number: int = value[key]
			var label := "%d%%" % number
			if key in ["video", "storyboard"]:
				label = tr("sync.on" if number else "sync.off")
			lines.append(tr("sync." + key) + "  " + label)
	return ("\n" if id == "lanes" else "    ·    ").join(lines)

func _expand_actions(expanded: bool) -> void:
	_rows.actions.get_node("Expand").text = "sync.collapse" if expanded else "sync.expand"
	%Rows.get_node("ActionList").visible = expanded
	if expanded:
		_actions_in.play()

func _choices() -> Array:
	var selected := []
	for id: String in FIELDS:
		var toggle: CheckButton = _rows[id].get_node("Toggle")
		if toggle.button_pressed and not toggle.disabled:
			selected.append(id)
	return selected

func _buttons() -> void:
	var waiting_for_skin: bool = not _profile.is_empty() and not _profile.skin and not _profile.skin_error
	if waiting_for_skin:
		_rows.skin.get_node("Toggle").disabled = not %Automatic.button_pressed
	var choices := _choices()
	%Path.disabled = _applying or _paths.is_empty()
	%Browse.disabled = _applying or not _model
	%Refresh.disabled = _applying or _reading or not _model
	%Stop.disabled = _applying
	%Close.disabled = _applying
	%Cancel.disabled = _applying and "catalog" not in choices
	%Apply.disabled = _applying or _reading or choices.is_empty()
	%Automatic.disabled = _applying or _reading or (not waiting_for_skin and (choices.is_empty() or choices == ["library"]))
	%Apply.text = "sync.apply_mount" if "library" in choices else "sync.apply"
	%Rows.process_mode = Node.PROCESS_MODE_DISABLED if _applying else Node.PROCESS_MODE_INHERIT
	%Rows.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED if _applying else Control.MOUSE_BEHAVIOR_INHERITED

func _status(message: String, warning := false) -> void:
	%Status.text = message
	%Status.tooltip_text = message
	%Status.theme_type_variation = &"Warning" if warning else &"Caption"

func _stop() -> void:
	if _model.stop() != OK:
		_status(tr("settings.save_error"), true)
		return
	%Stop.hide()
	%Automatic.sync(false)
	_status(tr("sync.stopped"))

func _apply() -> void:
	if _applying or _reading or not _profile:
		return
	_applying = true
	_buttons()
	%Cancel.text = "keys.cancel"
	_status(tr("sync.catalog_working") if "catalog" in _choices() else tr("sync.working"))
	_model.apply(_profile, _choices(), %Automatic.button_pressed)

func _catalog_result(report: Dictionary) -> String:
	var label: Label = _rows.catalog.get_node("Detail")
	label.text = tr("sync.catalog_result") % [report.added, report.duplicates, report.errors.size()]
	var problems := PackedStringArray()
	for issue: String in report.errors:
		problems.append(Issues.render(issue))
	label.tooltip_text = "\n".join(problems) if problems else label.text
	return label.text

func _completed(errors: PackedStringArray, skipped: PackedStringArray, mount: String) -> void:
	_applying = false
	_mount = mount
	%Stop.visible = _model.automatic
	%Cancel.text = "common.done"
	_buttons()
	var notes := PackedStringArray()
	var report: Dictionary = _model.catalog_report
	if report:
		var summary := _catalog_result(report)
		if report.errors:
			notes.append(summary)
	for error in errors:
		notes.append(Issues.render(error))
	if skipped:
		var names := PackedStringArray()
		for key in skipped:
			names.append(key if key.ends_with("K") else tr("keys." + key))
		notes.append(tr("sync.skipped") % ", ".join(names))
	if not notes:
		_status(tr("sync.following" if _model.automatic else "sync.done"))
		if mount:
			_close()
	else:
		%Cancel.text = "keys.select" if mount else "common.done"
		_status("  ".join(notes), true)

func _input(event: InputEvent) -> void:
	if visible and event is InputEventKey and event.pressed and event.keycode == KEY_ESCAPE \
			and not $File.visible and not %Path.get_popup().visible:
		get_viewport().set_input_as_handled()
		if not event.echo:
			_close()

func _close() -> void:
	if _applying and %Cancel.disabled:
		return
	if _model:
		_model.edit(false)
	hide()
	closed.emit(_mount)
	if get_tree().current_scene == self:
		get_tree().quit()
