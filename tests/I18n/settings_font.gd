extends SceneTree
## Check the primary face directly. Font.has_char() may find a thinner fallback.

func _initialize() -> void:
	var theme := load("res://pages/settings/panel.tres") as Theme
	var server := TextServerManager.get_primary_interface()
	var face := theme.default_font.get_rids()[0]
	var missing := ""
	var messages := 0
	for path in ProjectSettings.get_setting("internationalization/locale/translations"):
		var catalog := load(path) as Translation
		for key in catalog.get_message_list():
			if not (key.begins_with("probe.") or key.begins_with("keys.") or key.begins_with("settings.")):
				continue
			messages += 1
			for ch in String(catalog.get_message(key)):
				if not ch.strip_edges().is_empty() and ch not in missing and not server.font_has_char(face, ch.unicode_at(0)):
					missing += ch
	if not missing.is_empty():
		printerr("Settings font missing: ", missing)
	print("Settings font: %d messages, %d missing glyphs" % [messages, missing.length()])
	quit(0 if messages > 0 and missing.is_empty() else 1)
