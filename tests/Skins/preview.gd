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
	var panel := preload("res://pages/skins/skins.tscn").instantiate()
	root.add_child(panel)
	await panel.library.Finished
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
			panel.library.RefreshMenu()
			var art: Dictionary = await panel.library.MenuLoaded
			checked_menu = art.get("accent") == Color("ffc04b") and art.has("logo") and art.has("home") and art.has("selection") and panel.preview.HasResultBackdrop()
			var home = load("res://pages/home/home.tscn").instantiate()
			root.add_child(home)
			var original: Texture2D = home.get_node("Menu/Logo").texture
			var stage: Texture2D = home.get_node("Backdrop").texture
			home.apply_menu_skin(art)
			checked_menu = checked_menu and home.get_node("Menu/Logo").texture == art.get("logo") and home.get_node("Backdrop").texture == art.get("home")
			var nav: Control = home.get_node("Menu")
			var buttons: Array = nav.entries
			var drawer: Control = home.settings.get_node("Drawer")
			checked_menu = checked_menu and buttons[0].size.y == 72 and buttons[0].position.y == buttons[3].position.y
			checked_menu = checked_menu and is_equal_approx(drawer.size.x, 1220) and is_equal_approx(drawer.size.y, 690)
			checked_menu = checked_menu and drawer.get_node("QuaverSidebar").visible and drawer.get_node("QuaverSidebar").size.x == 340
			if DisplayServer.get_name() != "headless":
				await RenderingServer.frame_post_draw
				var frame := root.get_texture().get_image()
				frame.resize(960, 540)
				frame.save_png(profile.path_join("menu.png"))
			nav.arrange_grid(Vector2(1180, 800), Vector2(12, 20))
			checked_menu = checked_menu and buttons[0].position.x == buttons[2].position.x and buttons[0].position.y < buttons[2].position.y
			home.apply_menu_skin({})
			checked_menu = checked_menu and home.get_node("Menu/Logo").texture == original and home.get_node("Backdrop").texture == stage
			checked_menu = checked_menu and buttons[0].position.x == buttons[3].position.x and drawer.size.x == 768 and not drawer.get_node("QuaverSidebar").visible
			home.queue_free()
	print("Etterna model ", checked_model, ", V2 menu & reset ", checked_menu)
	var items := []
	var labels := []
	for i in range(1, panel.list.item_count):
		items.append(panel.list.get_item_metadata(i))
		labels.append(panel.list.get_item_text(i))
	var picker := preload("res://pages/play/pause/skin_picker.tscn").instantiate()
	root.add_child(picker)
	picker.listed(items, "", "")
	var pause_list: ItemList = picker.get_node("List")
	var valid := labels.size() == 2 and "[Quaver]  Pulse" in labels and "[Etterna]  Pulse" in labels
	for i in labels.size():
		valid = valid and labels[i] == pause_list.get_item_text(i + 1)
	picker.queue_free()
	await process_frame
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(profile.path_join("preview.png"))
	panel.get_node("%Seven").pressed.emit()
	await panel.library.Finished
	await process_frame
	valid = valid and panel.list.item_count == 2 and panel.list.get_item_text(1) == "[Quaver]  Pulse"
	if valid:
		panel.list.item_selected.emit(1)
		var error: String = await panel.library.Finished
		await process_frame
		valid = error.is_empty() and panel.list.is_selected(1)
	print("Skin source labels ", labels, ", 7K filter and pause picker ", valid)
	quit(0 if valid and checked_model and checked_menu else 1)
