extends SceneTree
## Only Mod names stay in English when the game language changes.

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	TranslationServer.set_locale("zh_CN")
	var english := TranslationServer.get_translation_object("en")
	var mods := preload("res://pages/play/mods/mods.tscn").instantiate()
	mods.preview = true
	root.add_child(mods)
	mods.open("mods.done", null, false)
	_check(not mods.rate.get_node("Tempo").visible, "No BPM without a chart")
	mods._toggle("difficulty-adjust")
	var song := mods.get_node("Body/Song") as Label
	var drills := mods.get_node("Body/Drills") as OptionButton
	var group := mods.board.get_child(0).get_node("Header/Heading") as Label
	var detail: Control = mods.editor.sections["difficulty-adjust"]
	var detail_name := detail.get_node("Header/Name") as Label
	var tag := mods.get_node("Body/Footer/Tags").get_child(0) as BaseButton
	for locale in ["zh_CN", "ko", "ja", "en"]:
		TranslationServer.set_locale(locale)
		await process_frame
		var local := TranslationServer.get_translation_object(locale)
		_check(TranslationServer.get_locale() == locale and root.tr("mods.done") == local.get_message("mods.done"),
			"Outside picker " + locale)
		_check(song.atr(song.text) == "mods.done", "Song titles are raw metadata")
		_check(group.atr(group.text) == local.get_message("mods.tempo"), "Group " + locale)
		for path in ["Title", "Scope/Common", "Scope/All", "Customize", "Reset", "Done", "Hint/Replace/Caption"]:
			var control := mods.get_node("Body/" + path)
			_check(control.atr(control.text) == local.get_message(control.text), path + " " + locale)
		_check(mods.search.atr(mods.search.placeholder_text) == local.get_message("mods.find"), "Search " + locale)
		_check(drills.get_popup().atr(drills.get_item_text(1)) == local.get_message("drill.JK"), "Practice " + locale)
		_check(detail_name.atr(detail_name.text) == english.get_message("mods.DA"), "Detail title " + locale)
		_check(tag.atr(tag.tooltip_text) == english.get_message("mods.DA"), "Active Mod name " + locale)
		for tile in mods._buttons.values():
			var label := tile.get_node("Name") as Label
			_check(label.atr(label.text) == english.get_message("mods." + tile.code), "Mod name " + tile.code)
			var brief := tile.get_node("Brief") as Label
			_check(brief.atr(brief.text) == local.get_message("mods.brief." + tile.code), "Mod effect " + tile.code)
		for label: Label in detail.get_node("Options").find_children("*", "Label", true, false):
			if label.text.begins_with("mods."):
				_check(label.atr(label.text) == local.get_message(label.text), "Mod option " + label.text)
		for term in ["DT", "Double Time", root.tr("mods.DT")]:
			mods.search.text = term
			_check(mods.search.refresh_matches() == "DT", "Mod search " + term)
		mods._clear_search()
		var hint := mods.get_node("Body/Hint/Description") as Label
		_check(mods.summary().codes == "DA" and hint.atr(hint.text) == local.get_message("mods.desc.DA"),
			"Selection and hint " + locale)
	mods._close()
	print("English Mod names and localised controls: %d errors" % _errors)
	quit(_errors)

func _check(ok: bool, label: String) -> void:
	if not ok:
		_errors += 1
		printerr(label)
