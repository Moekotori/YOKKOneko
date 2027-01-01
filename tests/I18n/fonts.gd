extends SceneTree
## Read the packaged faces directly so the developer's system fonts cannot hide missing glyphs.

const LANGUAGE := preload("res://app/language.gd")
var _errors := 0
var _server := TextServerManager.get_primary_interface()

func _initialize() -> void:
	var chars := {}
	for name: String in LANGUAGE.OPTIONS.values():
		_collect(chars, name)
	for path in ProjectSettings.get_setting("internationalization/locale/translations"):
		var catalog := load(path) as Translation
		for key in catalog.get_message_list():
			_collect(chars, catalog.get_message(key))
	for style in ["body", "semibold", "bold", "display", "italic"]:
		_check(load("res://themes/fonts/" + style + ".tres"), chars, style)
	for path in ["themes/home", "pages/settings/panel", "pages/settings/drawer_panel"]:
		var theme := load("res://" + path + ".tres") as Theme
		_check(theme.default_font, chars, path)
	var song := preload("res://pages/song_select/theme.tres")
	_check(song.get_font("hero", "Song"), chars, "Song title")
	_check_face("zh_CN", "音", "MiSans")
	_check_face("ja", "音楽", "Noto Sans JP")
	_check_face("ko", "한국어", "Noto Sans KR")
	print("i18n fonts: %d characters, %d errors" % [chars.size(), _errors])
	quit(1 if _errors else 0)

func _collect(chars: Dictionary, message: String) -> void:
	for ch in message:
		if not ch.strip_edges().is_empty():
			chars[ch.unicode_at(0)] = ch

func _check(font: Font, chars: Dictionary, label: String) -> void:
	var faces := font.get_rids()
	var missing := ""
	for code: int in chars:
		if not faces.any(func(face: RID): return _server.font_has_char(face, code)):
			missing += chars[code]
	if missing:
		printerr(label, " missing ", missing)
		_errors += 1

func _check_face(locale: String, sample: String, family: String) -> void:
	var line := TextLine.new()
	line.add_string(sample, preload("res://themes/fonts/body.tres"), 22, locale)
	var glyphs := _server.shaped_text_get_glyphs(line.get_rid())
	if glyphs.is_empty() or not glyphs.all(func(g): return _server.font_get_name(g.font_rid).begins_with(family)):
		printerr(locale, " expected ", family, " for ", sample)
		_errors += 1
