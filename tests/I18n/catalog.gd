extends SceneTree
## Read the actual PO resources, bypassing TranslationServer's missing-key fallback.

const LANGUAGE := preload("res://app/language.gd")
var _errors := 0
var _key := RegEx.create_from_string('"([a-z][a-z0-9_]*\\.[A-Za-z][A-Za-z0-9_.]*)"')
var _message_id := RegEx.create_from_string('(?m)^msgid "(.+)"\\r?$')
var _format := RegEx.create_from_string(r"%(%|[-+0-9.]*[a-zA-Z])|\{[0-9]+(:[^}]*)?\}")

func _initialize() -> void:
	var catalogs := {}
	for path in ProjectSettings.get_setting("internationalization/locale/translations", []):
		var catalog := load(path) as Translation
		if not catalog or catalogs.has(catalog.locale):
			_fail("Missing or duplicate translation: " + path)
			continue
		if catalog.locale == "system" or not LANGUAGE.OPTIONS.has(catalog.locale):
			_fail("Catalog without a language option: " + path)
		_check_duplicates(path)
		catalogs[catalog.locale] = catalog
	for code in LANGUAGE.OPTIONS:
		if code != "system" and not catalogs.has(code):
			_fail("No catalog registered for " + code)
	var fallback: String = ProjectSettings.get_setting("internationalization/locale/fallback")
	var base: Translation = catalogs.get(fallback)
	if not base or not base.get_message_count():
		_fail("Missing fallback catalog: " + fallback)
		quit(1)
		return
	for catalog: Translation in catalogs.values():
		for key in base.get_message_list():
			var value := String(catalog.get_message(key))
			if value.strip_edges().is_empty():
				_fail("%s missing %s" % [catalog.locale, key])
			elif _signature(value) != _signature(base.get_message(key)):
				_fail("%s format mismatch in %s" % [catalog.locale, key])
		for key in catalog.get_message_list():
			if base.get_message(key) == &"":
				_fail("%s absent from fallback" % key)
	# Chart terminology and the short result labels use English in the Chinese UI.
	var chinese: Translation = catalogs.get("zh_CN")
	if chinese:
		var terms := preload("res://components/difficulty/pattern_names.gd").KEYS.values()
		terms.append_array(["select.chart_preview", "overview.short", "select.tap", "select.hold",
			"pattern.estimate", "pattern.below_zero"])
		terms.append_array(["play.results", "results.score", "results.accuracy", "results.max_combo",
			"results.misses", "results.grades", "results.early", "results.median", "results.late",
			"results.personal_best", "results.new_best", "results.first"])
		for term: String in terms:
			if chinese.get_message(term) != base.get_message(term):
				_fail("Expected English label in zh_CN: " + term)
	for folder in ["addons/neko_tracks", "app", "bridge", "components", "dev", "gameplay", "pages"]:
		_check_sources("res://" + folder, base)
	for message in preload("issue_sources.gd").new().check(base):
		_fail(message)
	# The controller editor builds its command labels from the active shortcut list.
	for action: String in preload("res://app/shortcuts.gd").ROUND:
		if base.get_message("keys." + action) == &"":
			_fail("Missing controller action " + action)
	const Status := preload("res://pages/downloads/status_badge.gd")
	for status: String in Status.COLORS:
		if base.get_message(Status.label_key(status)) == &"":
			_fail("Missing download status " + status)
	for reason: String in preload("res://pages/play/rotation/rotation.gd").COLORS:
		if base.get_message("rotation." + reason) == &"":
			_fail("Missing rotation reason " + reason)
	for tab: String in preload("res://pages/play/offset/offset.gd").TABS:
		for prefix in ["offset.", "offset.scope."]:
			if base.get_message(prefix + tab) == &"":
				_fail("Missing " + prefix + tab)
	# Mod names and descriptions are assembled from the menu's actual codes.
	var groups: Dictionary = preload("res://pages/play/mods/mods.gd").GROUPS
	for group in groups:
		if base.get_message("mods." + group) == &"":
			_fail("Missing Mod group " + group)
		for code in groups[group]:
			for prefix in ["mods.", "mods.desc."]:
				if base.get_message(prefix + code) == &"":
					_fail("Missing " + prefix + code)
	var mods := preload("res://bridge/ModBridge.cs").new()
	for item: Dictionary in mods.Catalog():
		mods.ResetMods()
		mods.ToggleMod(item.key)
		for option: Dictionary in mods.Options(item.key):
			if not option.name.begins_with("set_") and base.get_message("mods." + option.name) == &"":
				_fail("Missing Mod option " + option.name)
	mods.free()
	print("i18n: %d keys, %d locales, %d errors" % [base.get_message_count(), catalogs.size(), _errors])
	quit(1 if _errors else 0)

func _check_duplicates(path: String) -> void:
	# Loading a PO flattens repeated keys, hiding accidental overrides.
	var seen := {}
	for token in _message_id.search_all(FileAccess.get_file_as_string(path)):
		var key := token.get_string(1)
		if seen.has(key):
			_fail("%s repeats %s" % [path, key])
		seen[key] = true

func _signature(value: String) -> Array:
	# GDScript arguments are positional. Numbered .NET arguments can move.
	var sequential := []
	var numbered := []
	for token in _format.search_all(value):
		if token.get_string().begins_with("%"):
			sequential.append(token.get_string())
		else:
			numbered.append(token.get_string())
	numbered.sort()
	return [sequential, numbered]

func _check_sources(folder: String, base: Translation) -> void:
	for child in DirAccess.get_directories_at(folder):
		_check_sources(folder.path_join(child), base)
	for file in DirAccess.get_files_at(folder):
		if file.get_extension() not in ["gd", "tscn", "cs"]:
			continue
		var path := folder.path_join(file)
		for token in _key.search_all(FileAccess.get_file_as_string(path)):
			var id := token.get_string(1)
			# Filenames and the osu.direct mirror name also match the module.message pattern.
			if id in ["client.realm", "collection.db", "storage.ini", "skin.ini", "osu.direct"]:
				continue
			# Dynamic keys such as "mods.fail." + reason reference a family.
			if id.ends_with("."):
				if not Array(base.get_message_list()).any(func(key): return key.begins_with(id)):
					_fail("%s references missing prefix %s" % [path, id])
			elif base.get_message(id) == &"":
				_fail("%s references missing %s" % [path, id])

func _fail(message: String) -> void:
	_errors += 1
	printerr(message)
