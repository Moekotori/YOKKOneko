extends SceneTree
## Read the actual PO resources, bypassing TranslationServer's missing-key fallback.

const LANGUAGE := preload("res://app/language.gd")
var _errors := 0
var _key := RegEx.create_from_string('"([a-z][a-z0-9_]*\\.[A-Za-z][A-Za-z0-9_.]*)"')
var _format := RegEx.create_from_string(r"%(%|[-+0-9.]*[a-zA-Z])|\{[0-9]+(:[^}]*)?\}")

func _initialize() -> void:
	var catalogs := {}
	for path in ProjectSettings.get_setting("internationalization/locale/translations", []):
		var catalog := load(path) as Translation
		if not catalog or catalogs.has(catalog.locale):
			_fail("Missing or duplicate translation: " + path)
			continue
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
	for folder in ["app", "bridge", "components", "dev", "gameplay", "pages"]:
		_check_sources("res://" + folder, base)
	# The controller editor builds its command labels from the active shortcut list.
	for action: String in preload("res://app/shortcuts.gd").ROUND:
		if base.get_message("keys." + action) == &"":
			_fail("Missing controller action " + action)
	# Mod names and descriptions are assembled from the menu's actual codes.
	var groups: Dictionary = preload("res://pages/play/mods/mods.gd").GROUPS
	for group in groups:
		if base.get_message("mods." + group) == &"":
			_fail("Missing Mod group " + group)
		for code in groups[group]:
			for prefix in ["mods.", "mods.desc."]:
				if base.get_message(prefix + code) == &"":
					_fail("Missing " + prefix + code)
	print("i18n: %d keys, %d locales, %d errors" % [base.get_message_count(), catalogs.size(), _errors])
	quit(1 if _errors else 0)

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
			if id == "offset.scope_":
				for tab: String in preload("res://pages/play/offset/offset.gd").TABS:
					if base.get_message(id + tab) == &"":
						_fail("%s references missing %s" % [path, id + tab])
			elif id.ends_with("."):
				if not Array(base.get_message_list()).any(func(key): return key.begins_with(id)):
					_fail("%s references missing prefix %s" % [path, id])
			elif base.get_message(id) == &"":
				_fail("%s references missing %s" % [path, id])

func _fail(message: String) -> void:
	_errors += 1
	printerr(message)
