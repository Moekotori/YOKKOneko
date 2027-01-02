extends SceneTree
## Exercise the Windows drop classifier, PNG decoder, live preview and both lists.

func _initialize() -> void:
	_run.call_deferred()

func _pack(path: String, files: Dictionary) -> void:
	var zip := ZIPPacker.new()
	zip.open(path)
	for key in files:
		zip.start_file(key)
		zip.write_file(files[key])
		zip.close_file()
	zip.close()

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Set APPDATA and NEKO_ISOLATED_LIBRARY to the same temporary directory")
		quit(1)
		return
	preload("res://app/replay_preferences.gd").new().change(false)
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	create_timer(6.0).timeout.connect(func() -> void: quit(1))
	var qs := profile.path_join("Pulse.qs")
	var sm := profile.path_join("Pulse.smzip")
	var sheet := Image.create(64, 64 * 9, false, Image.FORMAT_RGBA8)
	for i in 9:
		var color := Color.from_hsv(fposmod(0.54 + i * 0.18, 1), 0.65, 1)
		for y in 54:
			var dx := int(sqrt(27 * 27 - (y - 27) * (y - 27)))
			sheet.fill_rect(Rect2i(32 - dx, i * 64 + y + 5, dx * 2, 1), color)
	var key := sheet.get_region(Rect2i(0, 0, 64, 64))
	var body := Image.create(64, 48, false, Image.FORMAT_RGBA8)
	body.fill_rect(Rect2i(9, 0, 46, 48), Color(0.37, 0.68, 1.0, 0.7))
	var files := {
		"skin.yml": ("FormatVersion: 2\nShared:\n  Brand: {AccentColor: '#FFC04B'}\nScreens:\n" +
			"  Main:\n    Logo: {Image: ui/mark.png}\n    Background: {Type: SolidColor, SolidColor: '#334477'}\n" +
			"    Actions: {FourColumnBreakpoint: 1400, Gap: 18, ButtonHeight: 72, Color: '#16274EEE'}\n" +
			"  Options:\n    Layout: {Width: 1220, Height: 690, SidebarWidth: 340}\n" +
			"  Selection:\n    Layout: {LeftPanelWidth: 760, RightPanelWidth: 1080}\n    Background: {Type: SolidColor, SolidColor: '#193055'}\n" +
			"  Results:\n    Background: {Type: SolidColor, SolidColor: '#995533'}").to_utf8_buffer(),
		"ui/mark.png": key.save_png_to_buffer(),
		"skin.ini": "[General]\nName=Pulse\nAuthor=Fixture\n[4K]\nColumnSize=82\nHitPosOffsetY=82\nColorObjectsBySnapDistance=True\nUseHitObjectSheet=True\n[7K]\nColumnSize=58".to_utf8_buffer(),
		"4k/HitObjects/note-hitobject-sheet@9x1.png": sheet.save_png_to_buffer()
	}
	for count in [4, 7]:
		for i in count:
			var prefix := "%dk/" % count
			if count == 7:
				files[prefix + "HitObjects/note-hitobject-%d.png" % (i + 1)] = key.save_png_to_buffer()
			files[prefix + "HitObjects/note-holdbody-%d.png" % (i + 1)] = body.save_png_to_buffer()
			files[prefix + "HitObjects/note-holdend-%d.png" % (i + 1)] = key.save_png_to_buffer()
			files[prefix + "Receptors/receptor-up-%d.png" % (i + 1)] = key.save_png_to_buffer()
	_pack(qs, files)
	_pack(sm, {
		"NoteSkins/dance/Pulse/metrics.ini": "[NoteDisplay]".to_utf8_buffer(),
		"NoteSkins/dance/Pulse/Down Tap Note.lua": ("local t=Def.ActorFrame{}\n" +
			"t.InitCommand=function(self) self:SetUpdateFunction(function(root,dt) root:GetChild('ring'):x(12*math.sin(GAMESTATE:GetSongBeat())) end) end\n" +
			"t[1]=Def.Sprite{Name='ring',Texture='_Down Tap Note',InitCommand=function(self) self:zoom(0.65) end}\n" +
			"t[2]=Def.Model{Meshes='model.txt',InitCommand=function(self) self:spin():effectmagnitude(0,90,0) end}\nreturn t").to_utf8_buffer(),
		"NoteSkins/dance/Pulse/model.txt": ("Meshes: 1\n\"face\" 0 -1\n3\n0 -1 -1 0 0 1 0\n0 1 -1 0 1 1 0\n0 0 1 1 0.5 0 0\n" +
			"1\n0 0 1\n1\n0 0 1 2 0 0 0 1\nBones: 1\n\"root\"\n\"\"\n0 0 0 0 0 0 0\n0\n2\n0 0 0 0\n30 0 0 1\n").to_utf8_buffer(),
		"NoteSkins/dance/Pulse/_Down Tap Note 1x9.png": sheet.save_png_to_buffer(),
		"NoteSkins/dance/Pulse/Down Hold Body Active.png": body.save_png_to_buffer(),
		"NoteSkins/dance/Pulse/Down Go Receptor.png": key.save_png_to_buffer()
	})
	var drop := preload("res://bridge/FileDrop.cs").new()
	root.add_child(drop)
	drop.Inspect(PackedStringArray([sm, qs]))
	var result: Dictionary = await drop.Identified
	if result.skins.size() != 2 or result.songs.size() != 0:
		push_error("Dropped skins were routed to songs")
		quit(1)
		return
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	var home := app.get_node("Home")
	var logo: Texture2D = home.get_node("Menu/Logo").texture
	var stage: Texture2D = home.get_node("Backdrop").texture
	var drawer: Control = home.settings.get_node("Drawer")
	var drawer_width := drawer.size.x
	var panel := app.get_node("Skins")
	panel.open()
	await panel.library.Finished
	if not panel.preview.is_processing():
		push_error("Opening the picker must resume the skin preview")
		quit(1)
		return
	var bundled := ["Frost Brick", "Soda Dot", "Lilac Arrow"]
	if panel.list.item_count != bundled.size() or not panel.list.is_selected(0) or panel.browser.active.info.name != bundled[0]:
		push_error("Fresh profiles must start on Frost Brick")
		quit(1)
		return
	for i in bundled.size():
		if panel.list.get_item_text(i) != "[DEFAULT]  " + bundled[i]:
			quit(1)
			return
	panel.list.item_selected.emit(2)
	var arrow_error: String = await panel.library.Finished
	if arrow_error or panel.get_node("%Remove").visible or panel.browser.active.info.name != "Lilac Arrow":
		push_error("Bundled arrow preview failed")
		quit(1)
		return
	var panel_width: float = panel.get_node("Panel").size.x
	var compare: Button = panel.get_node("%Compare")
	compare.button_pressed = true
	await process_frame
	var pin: Control = panel.get_node("%Reference")
	if not pin.visible or not is_equal_approx(panel.get_node("Panel").size.x, panel_width + pin.size.x):
		push_error("Pinning the skin did not expand the shared preview")
		quit(1)
		return
	var before: String = pin.get_node("Name").text
	var checked_model := false
	var checked_menu := false
	for path in result.skins:
		panel.import_skin(path)
		var error: String = await panel.library.Finished
		if not error.is_empty():
			push_error(error)
			quit(1)
			return
		await process_frame
		if path.ends_with(".smzip"):
			for child in panel.preview.get_children():
				if child is SubViewport:
					checked_model = true
					if DisplayServer.get_name() != "headless":
						await RenderingServer.frame_post_draw
						await RenderingServer.frame_post_draw
						var pixels: Image = child.get_texture().get_image()
						checked_model = pixels.get_used_rect().has_area() and pixels.get_pixel(96, 96).v > 0.1
						await RenderingServer.frame_post_draw
						await RenderingServer.frame_post_draw
						checked_model = checked_model and pixels.get_data() != child.get_texture().get_image().get_data()
		else:
			panel.get_node("%Pause").button_pressed = true
			panel.display.get_node("Top").value = 32
			panel.display.get_node("Bottom").value = 12
			await process_frame
			if not pin.visible or pin.get_node("Name").text != before or panel.get_node("%Active").text == before:
				push_error("The reference followed the new skin selection")
				quit(1)
				return
			if DisplayServer.get_name() != "headless":
				await RenderingServer.frame_post_draw
				root.get_texture().get_image().save_png("user://skin-compare.png")
			pin.get_node("Replace").pressed.emit()
			panel.display.get_node("Top").value = 0
			panel.display.get_node("Bottom").value = 0
			panel.get_node("%Pause").button_pressed = false
			compare.button_pressed = false
			if pin.visible or not is_equal_approx(panel.get_node("Panel").size.x, panel_width):
				push_error("The reference did not release its layout")
				quit(1)
				return
			await panel._close()
			await process_frame
			if panel.preview.is_processing():
				push_error("Hidden skin preview must stop before gameplay")
				quit(1)
				return
			var buttons: Array = home.get_node("Menu").entries
			checked_menu = home.get_node("Menu/Logo").texture == logo and home.get_node("Backdrop").texture == stage
			checked_menu = checked_menu and buttons.front().position.y < buttons.back().position.y and drawer.size.x == drawer_width
			panel.open()
			await panel.library.Finished
			var views: OptionButton = panel.get_node("%View")
			checked_menu = checked_menu and views.item_count == 2 and panel.preview.is_visible_in_tree()
			views.select(1)
			views.item_selected.emit(1)
			await process_frame
	print("Etterna model ", checked_model, ", gameplay-only preview and unchanged menu ", checked_menu)
	var items := []
	var labels := []
	for i in panel.list.item_count:
		items.append(panel.list.get_item_metadata(i))
		labels.append(panel.list.get_item_text(i))
	var picker := preload("res://pages/skins/chart_picker.tscn").instantiate()
	root.add_child(picker)
	picker.listed(items, 4, "4K")
	picker.previewed(items[0].id, 0.0, panel.display.values(), PackedStringArray(), "")
	var pause_list: ItemList = picker.list
	var valid := labels.size() == bundled.size() + 2 and "[Quaver]  Pulse" in labels and "[Etterna]  Pulse" in labels
	for i in labels.size():
		valid = valid and labels[i] == pause_list.get_item_text(i)
	picker.queue_free()
	await process_frame
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(profile.path_join("preview.png"))
	panel.get_node("%Seven").pressed.emit()
	await panel.library.Finished
	await process_frame
	var imported := bundled.size()
	valid = valid and panel.list.item_count == imported + 1 and panel.list.get_item_text(imported) == "[Quaver]  Pulse"
	if valid:
		panel.list.item_selected.emit(imported)
		var error: String = await panel.library.Finished
		await process_frame
		valid = error.is_empty() and panel.list.is_selected(imported)
	print("Skin source labels ", labels, ", 7K filter and pause picker ", valid)
	if valid:
		valid = await _check_picker(panel, imported)
		print("Skin search, keyboard, independent covers and trim ", valid)
	quit(0 if valid and checked_model and checked_menu else 1)

func _key(code: Key, ctrl := false, unicode := 0) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.ctrl_pressed = ctrl
		event.unicode = unicode
		event.pressed = down
		root.push_input(event, true)

func _check_picker(panel: Control, imported: int) -> bool:
	var list: ItemList = panel.list
	var search: LineEdit = panel.browser.search
	var sheet: Rect2 = panel.get_node("Panel").get_global_rect()
	var display: Control = panel.display
	var valid := panel.get_global_rect().encloses(sheet) and list.is_visible_in_tree() and display.is_visible_in_tree()
	valid = valid and sheet.encloses(display.get_global_rect()) and sheet.encloses(list.get_global_rect())
	valid = valid and list.get_global_rect().end.x <= panel.preview.get_global_rect().position.x
	valid = valid and panel.preview.get_global_rect().end.x <= display.get_global_rect().position.x
	valid = valid and is_equal_approx(panel.preview.size.aspect(), 16.0 / 9.0)
	_key(KEY_Q, false, 113)
	valid = valid and search.has_focus() and search.text == "q" and list.item_count == 1
	_key(KEY_ESCAPE)
	_key(KEY_F, true)
	valid = valid and search.has_focus()
	search.text = "fixture QUAVER"
	search.text_changed.emit(search.text)
	valid = valid and list.item_count == 1 and list.is_selected(0)
	search.text = "missing"
	search.text_changed.emit(search.text)
	valid = valid and list.item_count == 0 and panel.get_node("%Active").text == "Pulse"
	_key(KEY_ESCAPE)
	valid = valid and panel.visible and search.text.is_empty() and list.is_selected(imported)
	search.grab_focus()
	search.text = "default"
	search.text_changed.emit(search.text)
	_key(KEY_ENTER)
	if panel._busy:
		await panel.library.Finished
	valid = valid and list.item_count == imported and list.is_selected(0) and panel.get_node("%Remove").disabled
	for child in ["Variants", "Top", "Bottom", "Cut"]:
		valid = valid and display.get_node(child).is_visible_in_tree()
	display.get_node("Top").value = 26
	display.get_node("Bottom").value = 70
	display.get_node("Cut").value = 0.4
	valid = valid and display.values().top == 20 and search.text == "default"
	_key(KEY_ESCAPE)
	valid = valid and display.is_visible_in_tree() and search.text.is_empty() and list.is_selected(0)
	# Switching before the delayed save must commit both covers and trim to 7K.
	await panel._mode(4)
	await panel.library.Finished
	valid = valid and display.values().top == 0 and display.values().bottom == 0 and is_zero_approx(display.values().cut)
	panel.get_node("%Seven").pressed.emit()
	await panel.library.Finished
	await panel._close()
	panel.open()
	await panel.library.Finished
	var restored: Dictionary = display.values()
	return valid and list.is_selected(0) and restored.top == 20 and restored.bottom == 70 and is_equal_approx(restored.cut, 0.4)
