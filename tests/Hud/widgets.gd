extends SceneTree
## Use an empty APPDATA with NEKO_ISOLATED_LIBRARY set to the same directory.
const Profiles := preload("res://app/hud_profiles.gd")
const Draft := preload("res://pages/play/hud/draft.gd")
const SKIN_ID := "174dda75-14f1-44ef-bbbb-0c3402da7cc4"
var errors := 0
var editor: Control
var field: Control
var inspector: Control
var tools: Control

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		errors += 1
		push_error(message)

func _click(button: Control) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = button.get_global_transform_with_canvas() * (button.size * 0.5)
		event.global_position = event.position
		event.pressed = down
		root.push_input(event, true)

func _key(code: Key, ctrl := false) -> void:
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.ctrl_pressed = ctrl
		event.pressed = pressed
		root.push_input(event)

func _run() -> void:
	var folder := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if folder.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(folder + "/") \
			or FileAccess.file_exists(Profiles.FILE):
		printerr("Use a new isolated profile")
		quit(1)
		return
	root.size = Vector2i(1920, 1080)
	var tuning := preload("res://app/play_tuning.gd").new(true)
	editor = preload("res://pages/play/hud/editor.tscn").instantiate()
	editor.hide()
	root.add_child(editor)
	editor.open(tuning, preload("res://app/shortcuts.gd").new(), preload("res://app/play_visuals.gd").new(), false)
	field = editor.get_node("%Field")
	inspector = editor.get_node("%Inspector")
	tools = inspector.get_node("Appearance")
	await process_frame
	_landing()
	await _copies()
	await _text()
	await _pictures()
	editor._apply()
	await process_frame
	_persisted()
	_formats()
	print("HUD widgets: %d errors" % errors)
	quit(int(errors != 0))

func _landing() -> void:
	var clock: Rect2 = field.HudBounds("Progress")
	var accuracy: Rect2 = field.HudBounds("Accuracy")
	_check(clock.has_area() and is_equal_approx(clock.size.x, clock.size.y) and clock.size.x <= 30
		and clock.end.x < accuracy.position.x and is_equal_approx(clock.get_center().y, accuracy.get_center().y),
		"built-in progress is a small sector beside accuracy")
	for id: String in Profiles.EXTRAS + Profiles.TRAINING:
		editor._toggle(id)
		var bounds: Rect2 = field.HudBounds(id)
		_check(bounds.has_area() and not bounds.intersects(field.HudBounds("PlayArea")), "first show beside lanes " + id)
		if id == "Text":
			_check(field.get_node(id).text.contains("98.65%") and not editor._draft.current.Text.has("template"),
				"preview expands the default template without saving it")
		editor._toggle(id)
		editor._toggle(id)
		_check(bounds.is_equal_approx(field.HudBounds(id)), "re-enable preserves placement " + id)
	editor._replace(-1)

func _copies() -> void:
	var layout := {}
	for id: String in Profiles.ITEMS:
		layout[id] = {"visible": false}
		layout[id + "_2"] = {"center": Vector2(0.48,0.47), "style": "glass", "opacity": 65}
	field.SetHudLayout(layout, "Song", "Hard")
	await process_frame
	for id: String in Profiles.ITEMS:
		var copy := field.get_node(id + "_2") as Control
		_check(copy != null and copy.visible and not field.get_node(id).visible, "independent visibility " + id)
		_check(copy != null and is_equal_approx(copy.modulate.a, .65) and field.HudBounds(id + "_2").has_area(),
			"independent geometry " + id)
		if id in ["Progress", "Health"]:
			_check(copy.size.is_equal_approx(field.get_node(id).size), "keep gauge dimensions " + id)
		if id == "Health":
			_check(copy.get_node("Value").text == "83%" and is_equal_approx(copy.get_node("Bar").value, .83),
				"health copy shows the same sample percentage and fill")
	field.SetHudLayout({}, "", "")
	_check(not field.has_node("Clock_2") and not field.has_node("Keys_2"), "free copies after layout change")
	editor._replace(-4)
	editor._pick("PP")
	await process_frame
	var base: Rect2 = field.HudBounds("PP")
	_click(tools.get_node("Duplicate"))
	_check(editor._draft.selected == "PP_2" and not base.intersects(field.HudBounds("PP_2")), "place a new copy in a free spot")
	_click(tools.get_node("Looks/Neon"))
	_check(editor._draft.current.PP.style == "stripe" and editor._draft.current.PP_2.style == "neon", "styles per instance")
	_check(field.get_node("PP").theme_type_variation == &"HudStripe"
		and field.get_node("PP_2").theme_type_variation == &"HudNeon", "appearance updates actual typography")
	_key(KEY_D, true)
	_check(editor._draft.selected == "PP_3", "duplicate shortcut")
	_click(tools.get_node("Looks/Original"))
	_check(field.get_node("PP_3").theme_type_variation == &"HudCounter"
		and field.get_node("PP_2").theme_type_variation == &"HudNeon", "restore original typography on one copy")
	_key(KEY_DELETE)
	_check(not field.has_node("PP_3") and field.has_node("PP_2"), "delete shortcut removes only the selection")
	editor._toggle("PP")
	_check(field.get_node("PP_2").visible and not field.get_node("PP").visible, "edit original independently")
	editor._pick("PP_2")
	await process_frame
	_click(inspector.get_node("List/Items/PP_2/Delete"))
	_check(not field.has_node("PP_2"), "remove copy")
	editor._step(false)
	_check(field.has_node("PP_2") and editor._draft.selected == "PP_2", "undo removal restores selection")
	editor._step(true)
	_check(not field.has_node("PP_2"), "redo removal")
	editor._step(false)
	editor._switch(7)
	_check(not field.has_node("PP_2") and editor._draft.selected == "PP", "mode without a copy has a valid selection")
	editor._switch(4)
	_check(field.has_node("PP_2"), "return to saved mode draft")

func _text() -> void:
	editor._pick("Text")
	editor._duplicate()
	await process_frame
	var line: LineEdit = tools.get_node("Text/Value")
	line.grab_focus()
	line.text = "★  / {Title}"
	line.caret_column = 2
	line.text_changed.emit(line.text)
	line.release_focus()
	_click(tools.get_node("Text/Insert"))
	await process_frame
	var tokens: Control = inspector.get_node("Tokens")
	_check(tokens.visible and line.text == "★  / {Title}", "chooser does not insert accidentally")
	_click(tokens.get_node("Scroll/Grid").get_child(2))
	await process_frame
	_check(not tokens.visible and line.text == "★ {UR} / {Title}" and field.get_node("Text_2").text == "★ 82.4 / Blue Signal",
		"insert at caret and preview")
	line.release_focus()
	_check(field.get_node("Text").text.contains("174 BPM"), "original template unchanged")
	editor._step(false)
	_check(field.get_node("Text_2").text == "★  / Blue Signal", "undo variable insertion")
	editor._step(true)
	for group: Dictionary in preload("res://pages/play/hud/tokens.gd").GROUPS:
		var tokens_in_group := "{%s}" % "}{".join(group.keys())
		field.SetHudLayout({"Text": {"template": tokens_in_group, "visible": true}}, "Demo", "Easy")
		_check(not field.get_node("Text").text.contains("{"), "all offered variables expand")
	editor._refresh()

func _pictures() -> void:
	var source := "user://test-sticker.png"
	var image := Image.create(60, 30, false, Image.FORMAT_RGBA8)
	image.fill(Color("ff768890"))
	_check(image.save_png(source) == OK, "temporary picture")
	editor._pick("Image")
	editor._import_picture(source)
	var picture: TextureRect = field.get_node("Image")
	_check(picture.visible and picture.texture.get_size() == Vector2(60,30) and picture.size.aspect() == 2, "image aspect")
	DirAccess.remove_absolute(source)
	editor._duplicate()
	editor._draft.begin()
	editor._adjust("scale", 36)
	editor._adjust("style", "glass")
	editor._finish()
	await process_frame
	_check(field.get_node("Image_2").texture == picture.texture and is_equal_approx(field.get_node("Image_2").scale.x, .36)
		and field.get_node("Image_2").size.is_equal_approx(picture.size)
		and picture.scale == Vector2.ONE, "shared texture and aspect ratio, independent transforms")
	editor._draft.begin()
	editor._adjust("image", "f".repeat(64))
	editor._finish()
	_check(field.get_node("Image_2").texture == null and picture.texture != null
		and editor.get_node("%Hint").text == "hud.image_missing", "missing image hint, sibling unaffected")
	editor._step(false)
	_check(field.get_node("Image_2").texture == picture.texture, "undo restores image")

func _persisted() -> void:
	var store := Profiles.new(true)
	var data := store.layout(4)
	_check(data.has("Image_2") and data.has("Text_2") and data.has("PP_2"), "all copies survive reload")
	if not data.has("Image_2"):
		return
	_check(data.Text_2.template == "★ {UR} / {Title}" and data.PP_2.style == "neon" and not data.PP.get("visible", false), "styles and dynamic Unicode")
	var draft := Draft.new(store, 7, {})
	draft.select_skin(SKIN_ID)
	draft.copy_from("", 4)
	draft.selected = "PP_2"
	draft.change("opacity", 47)
	_check(draft.commit() == OK, "cross-skin copy")
	var restored := Profiles.new(true)
	var target := restored.layout(7, SKIN_ID)
	var display := restored.display(target)
	_check(display.Image_2.has("texture") and display.Image_2.texture.get_size() == Vector2(60,30)
		and not target.Image_2.has("texture"), "image remains available after deleting the source")
	_check(target.PP_2.opacity == 47 and restored.layout(4) == data, "independent skin and key layouts")
	var invalid := {"Text_1": {"visible": true}, "Text_02": {"scale": 90}, "PlayArea_3": {"width": 90},
		"Score_2": {"style": "bogus"}, "Image": {"image": "../not-a-file"}, "Text_2": {"template": "!".repeat(250)}}
	store.save({0: invalid}, SKIN_ID)
	var clean := store.layout(0, SKIN_ID)
	_check(clean.size() == 2 and clean.Score_2.is_empty() and clean.Text_2.template.length() == Profiles.TEMPLATE_LIMIT,
		"reject invalid IDs, styles and external paths")
	var capped := Draft.new(Profiles.new(), 4, {})
	capped.selected = "Image"
	for i in Profiles.IMAGE_LIMIT:
		capped.duplicate_item(Vector2(.25,.25))
	_check(not capped.can_duplicate() and capped.current.size() == Profiles.IMAGE_LIMIT - 1, "image limit")
	capped.selected = "Text"
	for i in Profiles.COPY_LIMIT:
		capped.duplicate_item(Vector2(.75,.25))
	_check(not capped.can_duplicate() and capped.current.size() == Profiles.COPY_LIMIT, "total copy limit")

func _formats() -> void:
	var pictures := preload("res://app/hud_pictures.gd").new()
	var wide := Image.create(2048, 512, false, Image.FORMAT_RGB8)
	wide.fill(Color("89a4fc"))
	var paths := ["user://test.jpg", "user://test.webp"]
	_check(wide.save_jpg(paths[0]) == OK and wide.save_webp(paths[1]) == OK, "generate samples")
	for path: String in paths:
		var id := pictures.import_file(path)
		_check(not id.is_empty(), "load " + path)
		if id.is_empty():
			continue
		var live := pictures.display({"Image": {"visible": true, "image": id}})
		_check(live.Image.texture.get_size() == Vector2(1024, 256), "proportional downsample " + path)
		pictures.finish({})
		_check(not FileAccess.file_exists(pictures.FOLDER + id + ".png"), "discard unsaved import")
