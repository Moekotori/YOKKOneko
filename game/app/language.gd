extends Node
## Bootstrap before any scene enters the tree. TranslationServer owns the active locale.

const PREFS := "user://language.cfg"
const OPTIONS := {
	"system": "settings.system",
	"zh_CN": "简体中文",
	"en": "English",
	"ko": "한국어",
	"ja": "日本語",
}

func _enter_tree() -> void:
	TranslationServer.set_locale(resolve(preference(), OS.get_locale()))

func resolve(choice: String, system_locale: String) -> String:
	if choice != "system" and OPTIONS.has(choice):
		return choice
	var locale := TranslationServer.standardize_locale(system_locale.replace("-", "_"))
	var language := locale.get_slice("_", 0).to_lower()
	for code: String in OPTIONS:
		if code != "system" and code.get_slice("_", 0) == language:
			return code
	return ProjectSettings.get_setting("internationalization/locale/fallback", "en")

func preference() -> String:
	var prefs := ConfigFile.new()
	if prefs.load(PREFS) == OK:
		var value: Variant = prefs.get_value("ui", "language", "system")
		if value is String and OPTIONS.has(value):
			return value
	return "system"

func choose(choice: String) -> Error:
	if not OPTIONS.has(choice):
		return ERR_INVALID_PARAMETER
	var prefs := ConfigFile.new()
	prefs.set_value("ui", "language", choice)
	var error := prefs.save(PREFS)
	if error == OK:
		TranslationServer.set_locale(resolve(choice, OS.get_locale()))
	return error
