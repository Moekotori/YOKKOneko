extends "browser.gd"
## Run with a fresh, isolated APPDATA. The generated skin supports 4K only.

func _install(library: Node) -> bool:
	var folder := OS.get_user_data_dir().path_join("dan-skin")
	DirAccess.make_dir_recursive_absolute(folder)
	var ini := FileAccess.open(folder.path_join("skin.ini"), FileAccess.WRITE)
	ini.store_line("[General]\nName: Dan test\n[Mania]\nKeys: 4\nColumnWidth: 48,48,48,48")
	for i in 4:
		ini.store_line("NoteImage%d: note" % i)
	ini.close()
	var note := Image.create(64, 12, false, Image.FORMAT_RGBA8)
	note.fill(Color.WHITE)
	note.save_png(folder.path_join("note.png"))
	library.ImportFiles(PackedStringArray([folder]))
	var error: String = await library.Finished
	return error.is_empty()

func _capture(name_text: String) -> void:
	if "--capture" in OS.get_cmdline_user_args() and DisplayServer.get_name() != "headless":
		await create_timer(0.24).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://" + name_text + ".png")

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_DAN") or OS.get_environment("NEKO_ISOLATED_DAN") != OS.get_environment("APPDATA"):
		push_error("Use a fresh temporary APPDATA with matching NEKO_ISOLATED_DAN")
		quit(1)
		return
	TranslationServer.set_locale("zh_CN")
	root.size = Vector2i(2560, 1440)
	var audio := load("res://app/WindowsAudio.cs").new() as Node
	root.add_child(audio)
	audio.SetGain(0.0)
	_page = load("res://pages/play/play.tscn").instantiate()
	root.add_child(_page)
	var library := load("res://app/SkinLibrary.cs").new() as Node
	root.add_child(library)
	var picker := _page.get_node("SkinPicker")
	library.Preview = picker.preview
	_page.bind_skins(library)
	if not await _install(library):
		push_error("Fixture import failed")
		quit(1)
		return
	_page.open(audio, {"mode": 0, "id": "", "hz": 48000, "frames": 0}, {}, preload("courses.gd").make())
	var select := _page.get_node("Select")
	var dan := _page.get_node("Dan")
	var detail := dan.get_node("Frame/Detail")
	var header := dan.get_node("Frame/Header")
	var button := header.get_node("Skins")
	var model := _page.get_node("Round")
	model.RawInputEnabled = false
	_end = Time.get_ticks_msec() + 6500
	if not await _wait(func(): return not select._busy() and select._chart.has("index"), "library"): return
	select.dan_requested.emit(-1, false)
	if not await _wait(func(): return detail.is_visible_in_tree(), "local course"): return
	_click(header.get_node("Keys/Seven"))
	_click(button)
	if not await _wait(func(): return picker.visible and not picker._busy, "7K picker"): return
	var builtin_count: int = picker.list.item_count
	_check(picker._keys == 7 and builtin_count == 4, "Exclude 4K skin on 7K")
	_key(KEY_ESCAPE)
	_check(not picker.visible and dan.visible and not select.can_process(), "Cancel only the picker")
	_click(header.get_node("Keys/Four"))
	_key(KEY_RIGHT)
	_key(KEY_RIGHT)
	var slot: int = detail.get_node("Tracks").selected
	await _capture("dan-skins")
	_click(button)
	if not await _wait(func(): return picker.visible and not picker._busy, "4K picker"): return
	_key(KEY_LEFT)
	_check(slot == 1 and detail.get_node("Tracks").selected == slot, "Preserve selected song")
	if picker._keys != 4 or picker.list.item_count != builtin_count + 1:
		push_error("Expected the built-ins and the 4K fixture")
		quit(1)
		return
	var id: String = picker.list.get_item_metadata(builtin_count).id
	picker.list.select(builtin_count)
	picker.list.item_selected.emit(builtin_count)
	if not await _wait(func(): return not picker._busy, "preview"): return
	await _capture("dan-picker")
	_click(picker.get_node("%Apply"))
	if not await _wait(func(): return not picker.visible, "apply"): return
	_check(not select.can_process() and header.keys == 4 and detail.get_node("Tracks").selected == slot, "Return to 4K")
	for practice in [false, true]:
		_key(KEY_RIGHT if practice else KEY_LEFT)
		_key(KEY_RIGHT if practice else KEY_LEFT)
		_key(KEY_ENTER, false, practice)
		if not await _wait(func(): return _page._state == "playing", "play"): return
		_check(model.Position().has("dan") != practice and _page.get_node("Field").HudSkinId() == id,
			"Load selected skin in challenge and practice")
		model.Leave()
		if not await _wait(func(): return detail.is_visible_in_tree() and not dan.returning, "return"): return
	_key(KEY_ESCAPE)
	if not await _wait(func(): return select.can_process() and not select._busy(), "song select"): return
	select.bars.get_node("Header/Skins").pressed.emit()
	if not await _wait(func(): return picker.visible and not picker._busy, "regular picker"): return
	_key(KEY_ESCAPE)
	_check(select.can_process() and not dan.visible and not picker.visible, "Restore ordinary song selection")
	print("Dan skins: ", "failed" if _failed else "passed")
	quit(int(_failed))
