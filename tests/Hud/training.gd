extends SceneTree
## Optional visual check with --rendering-method gl_compatibility and NEKO_TEST_OUT.
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		errors += 1
		push_error(message)

func _snap(name: String) -> void:
	var folder := OS.get_environment("NEKO_TEST_OUT")
	if folder.is_empty() or DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(folder.path_join(name + ".png"))

func _run() -> void:
	TranslationServer.set_locale("zh_CN")
	root.size = Vector2i(2560, 1440)
	var editor = preload("res://pages/play/hud/editor.tscn").instantiate()
	root.add_child(editor)
	var field: Control = editor.get_node("%Field")
	await process_frame
	for keys in [4, 7]:
		editor._switch(keys)
		var preset: OptionButton = editor.get_node("%Preset")
		var option := -1
		for i in preset.item_count:
			if preset.get_item_metadata(i) == -5:
				option = i
		_check(option > 0, "training preset available")
		preset.item_selected.emit(option)
		editor._pick("Curve")
		await process_frame
		_check(editor.get_node("%Inspector/Tabs/Training").button_pressed, "dedicated training controls")
		var boxes := [field.HudBounds("PlayArea")]
		for id in ["DanMeter", "Run", "Load", "Bias", "Target", "Curve", "Keys", "Track"]:
			var rect: Rect2 = field.HudBounds(id)
			_check(field.get_node(id).visible and rect.has_area(), "%dK enabled %s" % [keys, id])
			for box: Rect2 in boxes:
				_check(not rect.intersects(box), "%s has clear space %s vs %s" % [id, rect, box])
			boxes.append(rect)
		_check(field.get_node("DanMeter/Performance").text == ("ZETA MID-LOW" if keys == 4 else "REGULAR 10 MID"),
			"performance uses the current ladder")
		_check(field.get_node("DanMeter/Margin").text == "3.98% TO CLEAR", "live clear gap")
		var options: OptionButton = editor.get_node("%Inspector/Edit/Metric")
		_check(options.visible and options.item_count == 5, "show all curve types")
		options.item_selected.emit(1)
		_check(editor._draft.current.Curve.metric == 1, "change metric")
		editor._step(false)
		_check(not editor._draft.current.Curve.has("metric"), "undo metric")
		var folder := OS.get_environment("NEKO_TEST_OUT")
		if folder and OS.get_environment("NEKO_ISOLATED_ROUND") == "1":
			var pack := preload("res://app/hud_pack.gd")
			var layout := folder.path_join("Training-%dK.ynhud" % keys)
			_check(pack.write(layout, editor._draft.current), "export training preset")
			var restored: Dictionary = pack.read(layout, editor._tuning.hud.pictures)
			_check(restored.get("items") == editor._draft.current, "reopen training preset")
		if keys == 7:
			await _snap("training-editor")
			editor._preview(true)
			await process_frame
			await _snap("training")
			editor._preview(false)
			var share: MenuButton = editor.get_node("%Share")
			share.about_to_popup.emit()
			_check(share.visible and not share.get_popup().is_item_disabled(share.get_popup().get_item_index(2)),
				"export selected widget available")
			if folder and OS.get_environment("NEKO_ISOLATED_ROUND") == "1":
				var dialog: FileDialog = share.get_node("File")
				var path := folder.path_join("curve.ynhud")
				dialog.use_native_dialog = false
				for action in [2, 0]:
					share.get_popup().id_pressed.emit(action)
					dialog.hide()
					dialog.file_selected.emit(path)
				_check(editor._draft.current.has("Curve_2") and field.get_node("Curve_2").visible,
					"editor exports and reimports the selection")
				editor._step(false)
				_check(not editor._draft.current.has("Curve_2"), "undo import")
	var tabs: Control = editor.get_node("%Inspector/Tabs")
	for locale in ["zh_CN", "en", "ja", "ko"]:
		TranslationServer.set_locale(locale)
		await process_frame
		var edge := 0.0
		for tab: Button in tabs.get_children():
			_check(tab.position.x >= edge and tab.position.x + tab.size.x <= tabs.size.x,
				"%s fits %s, %.1f at %.1f" % [locale, tab.name, tab.size.x, tab.position.x])
			edge = tab.position.x + tab.size.x
	editor.close()
	print("Training HUD: %d errors" % errors)
	quit(int(errors != 0))
