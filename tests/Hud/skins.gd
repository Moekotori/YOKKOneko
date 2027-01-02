extends SceneTree
## Run with APPDATA and NEKO_ISOLATED_LIBRARY set to the same temporary directory.
const Profiles := preload("res://app/hud_profiles.gd")
const Tuning := preload("res://app/play_tuning.gd")
const Shortcuts := preload("res://app/shortcuts.gd")
const Visuals := preload("res://app/play_visuals.gd")
var _editor: Control
var _chooser: Control
var _field: Control
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(value: bool, message: String) -> void:
	if not value:
		_errors += 1
		push_error(message)

func _png(width: int, height: int, ink := Color.WHITE) -> PackedByteArray:
	var img := Image.create(width, height, false, Image.FORMAT_RGBA8)
	img.fill(ink)
	return img.save_png_to_buffer()

func _padded_key(bottom: int) -> PackedByteArray:
	var img := Image.create(64, 160, false, Image.FORMAT_RGBA8)
	img.fill(Color.TRANSPARENT)
	img.fill_rect(Rect2i(0, 35, 64, bottom - 35), Color.WHITE)
	return img.save_png_to_buffer()

func _hint_glow() -> PackedByteArray:
	var img := Image.create(16, 160, false, Image.FORMAT_RGBA8)
	for y in 160:
		img.fill_rect(Rect2i(0, y, 16, 1), Color(.55, .65, 1, .58 * y / 159))
	return img.save_png_to_buffer()

func _side_art() -> PackedByteArray:
	var img := Image.create(384, 64, false, Image.FORMAT_RGBA8)
	img.fill(Color.TRANSPARENT)
	img.fill_rect(Rect2i(0, 0, 6, 64), Color.WHITE)
	img.fill_rect(Rect2i(60, 0, 220, 64), Color.WHITE)
	return img.save_png_to_buffer()

func _pack(folder: String, name: String, files: Dictionary) -> String:
	var path := folder.path_join(name)
	var zip := ZIPPacker.new()
	zip.open(path)
	for file: String in files:
		zip.start_file(file)
		zip.write_file(files[file])
		zip.close_file()
	zip.close()
	return path

func _packages(folder: String) -> Array[String]:
	var note := _png(24, 16)
	var digit := _png(24, 34)
	var padded := {
		"skin.ini": "[General]\nName: Padded\n[Mania]\nKeys: 4\nHitPosition: 435\nColumnWidth: 66,66,66,66".to_utf8_buffer(),
		"mania-stage-hint.png": _hint_glow(), "mania-stage-right.png": _side_art(),
		"scorebar-colour.png": _png(1, 1, Color.TRANSPARENT),
		"mania-note1.png": note, "mania-key1.png": _padded_key(90), "mania-key2.png": _padded_key(90),
		"mania-key1D.png": _padded_key(90), "mania-key2D.png": _padded_key(120)
	}
	var mania := {
		"skin.ini": "[General]\nName: Circles\nAuthor: Rin\n[Mania]\nKeys: 4\nUpsideDown: 1\nColumnWidth: 42,42,42,42".to_utf8_buffer(),
		"mania-note1.png": note, "mania-hit300g.png": _png(1, 1, Color.TRANSPARENT),
		"mania-hit300.png": _png(128, 48), "scorebar-colour.png": _png(180, 18),
		"score-dot.png": digit, "score-percent.png": _png(4098, 32)
	}
	var quaver := {
		"skin.ini": "[General]\nName=Orbit\n[4K]\nColumnSize=65\n[7K]\nColumnSize=49".to_utf8_buffer(),
		"4k/HitObjects/note-hitobject-1.png": note, "7k/HitObjects/note-hitobject-1.png": note,
		"numbers/score-decimal.png": digit, "numbers/score-percent.png": digit,
		"health/health-foreground.png": _png(14, 180), "judgements/judge-marv.png": _png(100, 34)
	}
	for i in 10:
		mania["score-%d.png" % i] = digit
		quaver["numbers/score-%d.png" % i] = digit
		quaver["numbers/combo-%d.png" % i] = digit
	return [_pack(folder, "Orbit.qs", quaver), _pack(folder, "Pulse.smzip", {
		"NoteSkins/dance/Pulse/metrics.ini": "[NoteDisplay]".to_utf8_buffer(),
		"NoteSkins/dance/Pulse/Down Tap Note.png": note,
		"NoteSkins/dance/Pulse/Down Go Receptor.png": note
	}), _pack(folder, "Padded.osk", padded), _pack(folder, "Circles.osk", mania)]

func _settled() -> void:
	while _chooser.get_node("Select/Name").text == "skins.loading":
		await process_frame
	await process_frame
	_check(not _chooser.get_node("Select").disabled and not _chooser._failed, "list and skin loaded")

func _pick(name: String) -> void:
	for info: Dictionary in _chooser._items:
		if name == info.name or name == info.format:
			_chooser._choose(info.id)
			await _settled()
			return
	_check(false, "Missing skin " + name)

func _default_feedback() -> void:
	for name in ["Frost Brick", "Soda Dot", "Lilac Arrow"]:
		await _pick(name)
		for layout in [{}, {"PlayArea": {"height": 55}, "Combo": {"scale": 135}, "Rating": {"scale": 120}}]:
			_field.SetHudLayout(layout, "", "")
			var combo: Rect2 = _field.HudBounds("Combo")
			var rating: Rect2 = _field.HudBounds("Rating")
			_check(combo.end.y + 6 <= rating.position.y and is_equal_approx(combo.get_center().x, rating.get_center().x),
				name + " reserves separate combo and judgement rows")
	_field.SetHudLayout({"Rating": {"center": Vector2(.25, .65)}}, "", "")
	_check(_field.HudBounds("Rating").get_center().is_equal_approx(_field.size * Vector2(.25, .65)),
		"manual judgement placement wins")
	_field.SetHudLayout({}, "", "")

func _move(id: String) -> void:
	_editor._pick(id)
	var before: Rect2 = _field.HudBounds(id)
	_editor._draft.begin()
	_editor._move(_field.size * .5)
	_editor._adjust("scale", 80)
	_editor._adjust("opacity", 70)
	_editor._finish()
	var after: Rect2 = _field.HudBounds(id)
	_check(_field.HudUsesArtwork(id) and not _field.get_node(id).visible, "retain artwork " + id)
	_check(after.get_center().is_equal_approx(_field.size * .5) and after.size.is_equal_approx(before.size * .8),
		"skin transform " + id)
	var source := _editor.get_node("%Inspector/Edit/Source")
	_check(source.visible and source.get_node("Skin").button_pressed, "has style option " + id)
	source.get_node("Builtin").pressed.emit()
	_check(not _field.HudUsesArtwork(id) and _field.get_node(id).visible, "local fallback " + id)
	_editor._step(false)
	_check(_field.HudUsesArtwork(id) and _field.HudBounds(id).is_equal_approx(after), "restore sprite " + id)
	_editor._duplicate()
	var copy := id + "_2"
	_check(_field.HudUsesArtwork(copy) and not _field.get_node(copy).visible, "duplicate uses skin artwork " + id)
	_editor._adjust("style", "glass")
	source.get_node("Builtin").pressed.emit()
	_check(_field.HudUsesArtwork(id) and not _field.HudUsesArtwork(copy) and _field.get_node(copy).visible,
		"native copy and skin original " + id)
	source.get_node("Skin").pressed.emit()
	_editor._pick(id)
	source.get_node("Builtin").pressed.emit()
	_check(not _field.HudUsesArtwork(id) and _field.HudUsesArtwork(copy) and _field.get_node(id).visible,
		"skin copy and native original " + id)
	_editor._toggle(id)
	_check(_field.HudUsesArtwork(copy) and not _field.get_node(copy).visible, "artwork survives hidden original " + id)
	_editor._remove(copy)
	_editor._restore()

func _score_group() -> void:
	var score: Rect2 = _field.HudBounds("Score")
	var acc: Rect2 = _field.HudBounds("Accuracy")
	_check(not _field.get_node("Ceiling").visible and not _field.HudDefaultVisible("Ceiling"), "MAX defaults off")
	_check(is_equal_approx(score.end.x, acc.end.x) and acc.position.y >= score.end.y - .01
		and acc.position.y - score.end.y < 8, "compact score and accuracy share the right edge")
	_check(acc.size.y <= 30, "compact accuracy")

func _area(reverse := false, gauge := false) -> void:
	_editor._pick("PlayArea")
	var original: Rect2 = _field.HudBounds("PlayArea")
	var score: Rect2 = _field.HudBounds("Score")
	var lanes: Control = _field.get_node("PlayArea/Lanes")
	_editor._draft.begin()
	_editor._adjust("scale", 70)
	_editor._adjust("width", 115)
	_editor._move(_field.size * Vector2(.57, .52))
	_editor._finish()
	var box: Rect2 = _field.HudBounds("PlayArea")
	_check(box.size.is_equal_approx(original.size * Vector2(.805, .7))
		and box.get_center().distance_to(_field.size * Vector2(.57, .52)) < 1,
		"area uses actual skin dimensions")
	if gauge:
		var health: Rect2 = _field.HudBounds("Health")
		_check(health.position.x >= box.end.x and health.end.y <= box.end.y and health.end.y > box.end.y - 40,
			"side gauge follows lanes")
	if reverse:
		_editor._adjust("scale", 145)
		_check(is_zero_approx(lanes.position.y) and lanes.scale.y > 1, "reverse zoom keeps top receptors")
		_check(_field.HudBounds("Score").is_equal_approx(score), "digit overlay unaffected by zoom")
	_editor._restore()
	_check(_field.HudBounds("PlayArea").is_equal_approx(original) and lanes.scale == Vector2.ONE, "restore skin area")

func _padded_rail() -> void:
	var stage: Rect2 = _field.HudBounds("PlayArea")
	# A pressed inner key leaves only 40 transparent legacy pixels at its foot.
	var edge := stage.end.y - 40.0 / 1.6 * stage.size.y / 480.0
	for show_ms in [false, true]:
		_field.SetHudLayout({"HitError": {"show_ms": show_ms}}, "", "")
		var rail: Rect2 = _field.HudBounds("HitError")
		_check(is_equal_approx(rail.get_center().x, stage.get_center().x)
			and rail.position.y > edge and rail.end.y <= stage.end.y, "fit below largest pressed key")
		_check(_field.get_node("HitError/Latest").visible == show_ms, "optional reading in padded slot")
	_field.SetHudLayout({"PlayArea": {"scale": 70, "center": Vector2(.5, 1)},
		"HitError": {"show_ms": true}}, "", "")
	_check(_field.HudBounds("HitError").end.x < _field.HudBounds("PlayArea").position.x,
		"prefer clear left side over detached artwork on the right")
	_field.SetHudLayout({}, "", "")

func _copy_layouts(tuning: Tuning) -> void:
	var origin: String = _chooser.browser.active.info.id
	_editor._pick("PlayArea")
	_editor._draft.begin()
	_editor._adjust("scale", 72)
	_editor._adjust("width", 116)
	_editor._finish()
	_editor._toggle("Keys")
	var draft: Dictionary = _editor._draft.current.duplicate(true)
	await _pick("Quaver")
	var target: String = _chooser.browser.active.info.id
	_check(not _field.get_node("Keys").visible and _editor._draft.current.is_empty(), "each skin starts independently")
	var area: Rect2 = _field.HudBounds("PlayArea")
	var copy: Control = _editor.get_node("%CopyLayout")
	_chooser.get_node("Copy").pressed.emit()
	_check(copy.visible and copy.browser.active.info.id == origin and copy.can_copy, "prefer edited source")
	_check(copy.preview == draft and _field.HudSkinId() == target and _editor._draft.current.is_empty(),
		"preview keeps target artwork and draft")
	var preview: Rect2 = _field.HudBounds("PlayArea")
	_check(_field.get_node("Keys").visible and is_equal_approx(preview.size.y, area.size.y * .72), "live copy preview")
	copy.get_node("Compare").button_down.emit()
	_check(_field.HudBounds("PlayArea").is_equal_approx(area), "hold to compare")
	copy.get_node("Compare").button_up.emit()
	_editor.get_node("%Cancel").pressed.emit()
	_check(_editor.visible and _editor._draft.current.is_empty() and not copy.visible, "cancel only the copy")
	var presets: OptionButton = _editor.get_node("%Preset")
	presets.item_selected.emit(presets.item_count - 1)
	var search: LineEdit = copy.browser.search
	search.text = "no such skin"
	search.text_changed.emit(search.text)
	_check(not copy.can_copy and _editor.get_node("%Apply").disabled
		and _field.HudBounds("PlayArea").is_equal_approx(area), "no hidden source after filtering")
	search.text = "rin osu"
	search.text_changed.emit(search.text)
	_check(copy.browser.list.item_count == 1 and copy.browser.active.info.id == origin, "find source by author and format")
	_editor.get_node("%Apply").pressed.emit()
	_check(not copy.visible and _editor._draft.current == draft and tuning.hud.layout(4, target).is_empty(),
		"copy updates draft only")
	_editor._step(false)
	_check(_editor._draft.current.is_empty(), "undo all copied changes at once")
	_editor._step(true)
	_editor._pick("PlayArea")
	_editor._draft.begin()
	_editor._adjust("scale", 92)
	_editor._finish()
	await _pick("Circles")
	_check(_editor._draft.current == draft, "changing a copy leaves the original intact")
	_editor._step(false)
	await _settled()
	_check(_editor._draft.skin == target and _field.HudSkinId() == target and _editor._draft.current == draft,
		"undo follows the skin that was edited")
	_editor._step(true)
	_check(_editor._draft.value("scale") == 92, "redo on target")
	_editor._switch(7)
	await _settled()
	await _pick("Quaver")
	_check(_editor._draft.current.is_empty(), "separate 7K profile")
	_editor._open_copy()
	copy.get_node("Panel/Modes/Four").pressed.emit()
	copy._pick(origin)
	_check(copy.can_copy and copy.preview == draft, "copy across keys without loading source skin")
	_editor._apply()
	_check(_editor._draft.mode == 7 and _field.HudSkinId() == target, "copy keeps the selected target and key mode")
	_editor._pick("Combo")
	_editor.get_node("%Inspector/Edit/Source/Builtin").pressed.emit()
	_editor._apply()
	var saved := Profiles.new(true)
	_check(saved.layout(4, origin) == draft and saved.layout(4, target).PlayArea.scale == 92, "persist both edited skins")
	_check(saved.layout(7, target).Combo.builtin and saved.layout(7, target).PlayArea.scale == 72, "persist copied 7K layout")
	_check(saved.layout(7).is_empty() and saved.layout(4).is_empty(), "previewing does not write to built-in")

func _run() -> void:
	var folder := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if folder.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(folder + "/"):
		printerr("Set APPDATA and NEKO_ISOLATED_LIBRARY to the same temporary directory")
		quit(1)
		return
	create_timer(5.0).timeout.connect(func() -> void: quit(1))
	root.size = Vector2i(2560, 1440)
	var library := load("res://app/SkinLibrary.cs").new() as Node
	library.Preview = load("res://gameplay/skins/SkinField.cs").new()
	library.add_child(library.Preview)
	root.add_child(library)
	for path in _packages(folder):
		library.ImportSkin(path, "")
		var error: String = await library.Finished
		_check(error.is_empty(), path.get_file() + " " + error)
	var selection := FileAccess.get_file_as_string("user://skins/selection.json")
	var tuning := Tuning.new(false)
	tuning.hud = Profiles.new(true)
	_editor = load("res://pages/play/hud/editor.tscn").instantiate()
	_editor.hide()
	root.add_child(_editor)
	_field = _editor.get_node("%Field")
	_chooser = _editor.get_node("%SkinChooser")
	_editor.open(tuning, Shortcuts.new(), Visuals.new(), false, {}, null, library)
	await _settled()
	_check(_chooser.browser.active.info.name == "Circles", "start with the active skin")
	_area(true)
	var reverse: Rect2 = _field.HudBounds("HitError")
	_check(reverse.end.y < _field.size.y * .25 and not reverse.intersects(_field.HudBounds("Progress"))
		and is_equal_approx(reverse.get_center().x, _field.HudBounds("PlayArea").get_center().x),
		"reverse rail fits between progress meter and receptors")
	_check(_field.HudBounds("Rating").size.x > 20, "skip blank judgement sample")
	_check(_field.get_node("Accuracy").visible, "oversized percent uses a readable fallback")
	_score_group()
	var clock: Rect2 = _field.HudBounds("Progress")
	var accuracy: Rect2 = _field.HudBounds("Accuracy")
	_check(is_equal_approx(clock.size.x, clock.size.y) and clock.end.x < accuracy.position.x
		and is_equal_approx(clock.get_center().y, accuracy.get_center().y), "osu! clock beside native accuracy")
	_editor._replace(-4)
	_check(not _field.get_node("Ceiling").visible, "live preset leaves MAX off")
	_editor._replace(-1)
	_score_group()
	for id in ["Score", "Combo", "Health", "Rating", "Progress"]:
		_move(id)
	_chooser._toggle()
	var search: LineEdit = _chooser.browser.search
	search.text = "rin osu"
	search.text_changed.emit(search.text)
	_check(_chooser.browser.list.item_count == 1, "filter by author and format")
	_chooser.dismiss()
	_chooser._toggle()
	_check(search.text.is_empty() and _chooser.browser.list.item_count >= 6, "clear filter on reopen")
	_chooser.dismiss()
	await _pick("Padded")
	_check(_field.HudUsesArtwork("Health") and not _field.get_node("Health").visible,
		"respect a skin that hides HP with a transparent pixel")
	_field.SetHudLayout({"Health": {"builtin": true}}, "", "")
	_check(_field.get_node("Health").visible and _field.get_node("Health/Value").text == "83%",
		"explicit built-in HP remains available")
	_field.SetHudLayout({}, "", "")
	_padded_rail()
	await _pick("Quaver")
	_check(not _field.HudUsesArtwork("Progress") and _field.get_node("Progress").visible,
		"leaving osu! restores the native progress sector")
	clock = _field.HudBounds("Progress")
	_check(is_equal_approx(clock.size.x, clock.size.y) and clock.size.x <= 30
		and not clock.intersects(_field.HudBounds("Accuracy")), "compact progress after switching skins")
	_score_group()
	_area(false, true)
	_check(not _field.HudBounds("HitError").intersects(_field.HudBounds("Health")), "rail clears side gauge")
	_check(_field.HudBounds("Health").size.y > _field.HudBounds("Health").size.x, "vertical gauge")
	for id in ["Score", "Accuracy", "Combo", "Health", "Rating"]:
		_move(id)
	await _pick("Etterna")
	_check(not _field.HudUsesArtwork("Health") and _field.get_node("Health").visible
		and _field.get_node("Health/Value").text == "83%", "missing gauge uses built-in HP")
	_score_group()
	_area()
	_check(Rect2(Vector2.ZERO, _field.size).encloses(_field.HudBounds("HitError"))
		and not _field.HudBounds("HitError").intersects(_field.HudBounds("Progress")),
		"receptor skin keeps timing rail clear")
	_check(_field.get_node("Combo").visible and _field.get_node("Score").visible, "notes-only skin")
	for name in ["aerial", "GenericTheme"]:
		await _pick(name)
		_area()
		var rail: Rect2 = _field.HudBounds("HitError")
		_check(_field.get_node("HitError").visible and not rail.intersects(_field.HudBounds("Health"))
			and not rail.intersects(_field.HudBounds("Progress")),
			"hit error bar clears the " + name + " gauge")
		if name == "aerial":
			_check(not rail.intersects(_field.HudBounds("Progress").grow(15)), "avoid moving progress star")
		_field.SetHudLayout({"HitError": {"show_ms": true}}, "", "")
		var latest: Label = _field.get_node("HitError/Latest")
		var ink := Color("ffcae6") if name == "aerial" else Color("87fff1")
		_check(latest.visible and latest.self_modulate.is_equal_approx(ink), name + " timing palette")
		if name == "aerial":
			var deck: Rect2 = _field.HudBounds("PlayArea")
			var reading: Rect2 = _field.HudBounds("HitError")
			_check(deck.encloses(reading) and is_equal_approx(reading.get_center().x, deck.get_center().x)
				and reading.end.y < _field.HudBounds("Health").position.y
				and not reading.intersects(_field.HudBounds("Progress").grow(15)), "aerial centred timing with ms")
		_field.SetHudLayout({}, "", "")
		for id in ["Combo", "Rating", "Health"]:
			_move(id)
		if name == "aerial":
			_move("Progress")
	_editor._switch(7)
	_editor._switch(4)
	await _settled()
	_check(_chooser.browser.active.info.name == "GenericTheme", "latest mode wins")
	_editor._switch(7)
	await _settled()
	_check(_chooser._items.all(func(item: Dictionary) -> bool: return 7 in item.keys), "only matching keys")
	await _default_feedback()
	_editor._switch(4)
	await _settled()
	await _default_feedback()
	await _pick("Circles")
	await _copy_layouts(tuning)
	_check(FileAccess.get_file_as_string("user://skins/selection.json") == selection, "read-only preview")
	print("HUD skins: %d errors" % _errors)
	quit(int(_errors != 0))
