extends RefCounted
## Core, importers and platform adapters live outside res://. Check the keys
## they send to Godot, including protocol codes expanded by the UI.

var _issue := RegEx.create_from_string(r'"(issue\.[a-zA-Z0-9_.]+)"')
var _literal := RegEx.create_from_string(
	r'new (\w+Exception)\(\s*(?:(?:nameof\([^)]+\)|parameterName),\s*)?\$?"([^"]+)"')
var _online := RegEx.create_from_string(r'new (?:OnlineException|Rejected)\("([a-z_]+)"')
var _download := RegEx.create_from_string(
	r'(?:new DownloadException\(|\bproblem = |string Code\(Exception exception\) => )([^;]+);')
var _code := RegEx.create_from_string(r'"([a-z0-9_]+)"')
var _missing := PackedStringArray()
var _seen := {}

func check(catalog: Translation) -> PackedStringArray:
	var repo := ProjectSettings.globalize_path("res://../").simplify_path()
	for folder in ["src", "platform", "game/app", "game/bridge", "game/gameplay", "server"]:
		_scan(repo.path_join(folder), catalog)
	if _seen.is_empty():
		_missing.append("No issue keys found in " + repo)
	print("i18n: %d C# error and protocol keys" % _seen.size())
	return _missing

func _scan(folder: String, catalog: Translation) -> void:
	for child in DirAccess.get_directories_at(folder):
		if child not in ["bin", "obj", ".godot", "build", "third_party"]:
			_scan(folder.path_join(child), catalog)
	for file in DirAccess.get_files_at(folder):
		if file.get_extension() != "cs":
			continue
		var path := folder.path_join(file)
		var source := FileAccess.get_file_as_string(path)
		for match in _issue.search_all(source):
			_require(catalog, path, match.get_string(1))
		for match in _online.search_all(source):
			_require(catalog, path, "net.err." + match.get_string(1))
		if folder.get_file() == "server":
			continue # Server startup diagnostics are not sent to clients.
		for match in _literal.search_all(source):
			if match.get_string(1) not in ["DownloadException", "OnlineException"]:
				_require(catalog, path, match.get_string(2))
		if "DownloadException" in source:
			for expression in _download.search_all(source):
				for code in _code.search_all(expression.get_string(1)):
					_require(catalog, path, "download." + code.get_string(1))

func _require(catalog: Translation, path: String, key: String) -> void:
	if _seen.has(key):
		return
	_seen[key] = true
	if catalog.get_message(key) == &"":
		_missing.append("%s references untranslated reason %s" % [path, key])
