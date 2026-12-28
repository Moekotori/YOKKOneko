extends Node
## Own the one-way link. The chooser and automatic checks share the same
## snapshot and commit path. Gameplay continues to use the normal settings.
signal offered
signal changed
signal completed(errors: PackedStringArray, skipped: PackedStringArray, mount: String)

const Profile := preload("res://app/osu_profile.gd")
const FILE := "user://osu-sync.cfg"
var source := preload("res://bridge/OsuSyncSource.cs").new()
var file := ""
var automatic := false
var selected: Array = []
var last_problem := ""
var catalog_report := {}
var _previous := {}
var _preferences := ConfigFile.new()
var _available: Callable
var _keys: RefCounted
var _visuals: RefCounted
var _tuning: RefCounted
var _skins: Node
var _speed: Node
var _timer := Timer.new()
var _editing := false
var _busy := false
var _generation := 0

func bind(keys: RefCounted, visuals: RefCounted, tuning: RefCounted, skins: Node, speed: Node, available: Callable) -> void:
	_keys = keys
	_visuals = visuals
	_tuning = tuning
	_skins = skins
	_speed = speed
	_available = available
	add_child(source)
	add_child(_timer)
	_timer.wait_time = 15.0
	_timer.timeout.connect(check)
	_preferences.load(FILE)
	file = str(_preferences.get_value("link", "file", ""))
	automatic = _preferences.get_value("link", "automatic", false) == true
	var chosen: Variant = _preferences.get_value("link", "selected", [])
	if chosen is Array:
		selected = chosen.filter(func(id): return id in Profile.GROUPS)
	for id: String in selected:
		_previous[id] = _preferences.get_value("source", id, null)
	if automatic and file:
		_timer.start()
		check.call_deferred()
	elif not _preferences.get_value("link", "guided", false):
		_offer.call_deferred()

func _offer() -> void:
	if _editing:
		return
	var request := _generation
	_discover.call_deferred(request)
	var reply: Array = await source.Found
	if request == _generation and not _editing and reply[0].size() > 0:
		offered.emit()

func _discover(request: int) -> void:
	if request == _generation:
		source.Discover(_keys.source)

func _exit_tree() -> void:
	_generation += 1
	_timer.stop()
	source.Cancel()

func dismiss() -> void:
	_preferences.set_value("link", "guided", true)
	_save()

func preferred() -> String:
	return file if file else _keys.source

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_IN and automatic:
		check.call_deferred()

func edit(active: bool) -> void:
	_generation += 1
	source.Cancel()
	_busy = false
	_editing = active
	if active:
		dismiss()

func stop() -> Error:
	_preferences.set_value("link", "automatic", false)
	var error := _save()
	if error == OK:
		automatic = false
		_timer.stop()
	else:
		_preferences.set_value("link", "automatic", automatic)
	return error

func _save() -> Error:
	var error := _preferences.save(FILE + ".tmp")
	return DirAccess.rename_absolute(FILE + ".tmp", FILE) if error == OK else error

func check() -> void:
	if _editing or _busy or not automatic or not file or not _available.call():
		return
	_busy = true
	var request := _generation
	_inspect.call_deferred(request)
	var reply: Array = await source.Inspected
	if request != _generation:
		return
	if _editing or not _available.call() or reply[1]:
		_busy = false
		last_problem = reply[1]
		return
	await apply(reply[0], selected, true, false)

func _inspect(request: int) -> void:
	if request == _generation:
		source.Inspect(file, "skin" in selected, "catalog" in selected)

func _import_catalog(request: int, path: String, entries: PackedStringArray) -> void:
	if request == _generation:
		source.ImportCatalog(_skins, path, entries)

func _prepare_skin(request: int, skin: Dictionary) -> void:
	if request == _generation:
		source.PrepareSkin(_skins, skin.path, skin.id)

func apply(data: Dictionary, choices: Array, follow: bool, manual := true) -> void:
	_busy = true
	var snapshot := Profile.groups(data)
	var pending := {}
	var errors := PackedStringArray()
	var skipped := PackedStringArray()
	for id: String in choices:
		if id in Profile.GROUPS and snapshot[id] and (manual or _previous.get(id) != snapshot[id]):
			pending[id] = snapshot[id]
	if data.skin_error and "skin" in choices:
		errors.append(data.skin_error)
	if data.catalog_error and "catalog" in choices:
		errors.append(data.catalog_error)
		pending.erase("catalog")
	if not manual and not pending:
		_busy = false
		last_problem = errors[0] if errors else ""
		return
	if manual:
		catalog_report.clear()
	if pending.has("catalog"):
		var old: Variant = _previous.get("catalog")
		var known: Dictionary = old.entries if not manual and old is Dictionary else {}
		var entries := PackedStringArray()
		for id: String in data.catalog:
			if known.get(id) != data.catalog[id]:
				entries.append(id)
		if entries:
			var request := _generation
			_import_catalog.call_deferred(request, data.file, entries)
			var report: Array = await source.CatalogImported
			if request != _generation:
				return
			if report[3]:
				errors.append(report[3])
				pending.erase("catalog")
			else:
				catalog_report = {"added": report[0], "duplicates": report[1], "errors": report[2]}
			if not manual and (_editing or not _available.call()):
				_busy = false
				return
	if pending.has("skin"):
		var request := _generation
		_prepare_skin.call_deferred(request, data.skin)
		var problem: String = await source.Prepared
		if request != _generation:
			return
		if not manual and (_editing or not _available.call()):
			source.Cancel()
			_busy = false
			return
		if not problem:
			problem = source.ApplySkin(_skins, manual)
		if problem:
			errors.append(problem)
			pending.erase("skin")
	if pending.has("actions") or pending.has("lanes"):
		var rows: Dictionary = pending.get("lanes", {}).duplicate()
		rows.merge(pending.get("actions", {}))
		var current: Dictionary = _keys.values
		var old_lanes: Variant = _previous.get("lanes")
		if data.file == file and rows.has("7K") and not rows.has("center_alt") and old_lanes is Dictionary \
				and old_lanes.get("center_alt") == current.center_alt:
			current = current.duplicate()
			current.center_alt = [KEY_NONE]
		var change := Profile.merge(current, rows)
		skipped = change.skipped
		if change.count > 0 and not _keys.apply(change.draft, data.file):
			pending.erase("lanes")
			pending.erase("actions")
			errors.append("keys.save_error")
	var tuning: Dictionary = pending.get("mix", {}).duplicate()
	tuning.merge(pending.get("offset", {}))
	if tuning and _tuning.write(tuning, "") != OK:
		pending.erase("mix")
		pending.erase("offset")
		errors.append("studio.save_error")
	if pending.has("visuals"):
		var values: Dictionary = pending.visuals
		_visuals.set_gameplay(bool(values.get("storyboard", _visuals.storyboard)), values.get("dim", _visuals.dim))
		_visuals.set_video(bool(values.get("video", _visuals.video)))
		if _visuals.save() != OK:
			pending.erase("visuals")
			errors.append("studio.save_error")
	if pending.has("speed") and not _speed.import_mania(pending.speed):
		pending.erase("speed")
		errors.append("speed.save_error")
	if manual:
		file = data.file
		selected = choices.filter(func(id): return id in Profile.GROUPS)
		automatic = follow and not selected.is_empty()
		_previous.clear()
		if _preferences.has_section("source"):
			_preferences.erase_section("source")
		_preferences.set_value("link", "file", file)
		_preferences.set_value("link", "automatic", automatic)
		_preferences.set_value("link", "selected", selected)
		if automatic:
			_timer.start()
		else:
			_timer.stop()
	for id: String in pending:
		_previous[id] = snapshot[id]
		_preferences.set_value("source", id, snapshot[id])
	if (manual or pending) and _save() != OK:
		errors.append("settings.save_error")
	last_problem = errors[0] if errors else ("sync.conflicts" if skipped else "")
	_busy = false
	if pending:
		changed.emit()
	if manual:
		completed.emit(errors, skipped, data.mount if "library" in choices and not data.mounted else "")
