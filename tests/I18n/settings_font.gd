extends SceneTree
## Round covers the settings copy except Hangul, which uses the bundled Korean face.

func _initialize() -> void:
	var theme := load("res://pages/settings/drawer_panel.tres") as Theme
	var server := TextServerManager.get_primary_interface()
	var face := theme.default_font.get_rids()[0]
	var korean := preload("res://themes/fonts/ja_ko_regular.tres").fallbacks[0].get_rids()[0]
	if not theme.default_font.get_rids().has(korean):
		printerr("Settings lost the Korean fallback")
		quit(1)
		return
	var missing := ""
	var messages := 0
	for path in ProjectSettings.get_setting("internationalization/locale/translations"):
		var catalog := load(path) as Translation
		for key in catalog.get_message_list():
			if not (key.begins_with("probe.") or key.begins_with("keys.") or key.begins_with("settings.")):
				continue
			messages += 1
			for ch in String(catalog.get_message(key)):
				var code := ch.unicode_at(0)
				var expected := korean if code >= 0xac00 and code <= 0xd7a3 else face
				if not ch.strip_edges().is_empty() and ch not in missing and not server.font_has_char(expected, code):
					missing += ch
	if not missing.is_empty():
		printerr("Settings font missing: ", missing)
	print("Settings font: %d messages, %d missing glyphs" % [messages, missing.length()])
	quit(0 if messages > 0 and missing.is_empty() else 1)
