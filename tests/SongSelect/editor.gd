extends SceneTree
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, text: String) -> void:
	if not ok:
		push_error(text)
		errors += 1

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560,1440)
	var editor := preload("res://pages/editor/editor.tscn").instantiate()
	root.add_child(editor)
	await process_frame
	var model := editor.get_node("Draft")
	editor.music(ProjectSettings.globalize_path("res://assets/audio/waterfall.ogg"),"Waterfall",108.0,7)
	var done: Array = await model.Completed
	_check(done[2].is_empty(), "open")
	if model.Page().count == 0:
		editor._edit(0,0,0,false)
		editor._edit(1,3,5,false)
		editor._edit(5,6,9,false)
		editor._edit(4,2,2,false)
		editor._edit(2,9,9,false)
		editor._edit(3,12,17,false)
		editor._edit(6,14,14,false)
	editor._history(false)
	editor._history(true)
	editor._save()
	done = await model.Completed
	_check(done[2].is_empty() and model.Page().count == 7, "saved chart")
	await process_frame
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://editor.png")
	editor._turn(1)
	_check(model.Page().bar == 1 and model.Page().notes.size() == 3, "second bar")
	editor.notification(Node.NOTIFICATION_APPLICATION_PAUSED)
	editor.music(ProjectSettings.globalize_path("res://assets/audio/waterfall.ogg"),"Waterfall",108.0,7)
	done = await model.Completed
	_check(done[1] == "restored" and model.Page().bar == 1, "checkpoint before suspension")
	editor._turn(-1)
	editor._save()
	await model.Completed
	editor._export(ProjectSettings.globalize_path("user://exports"))
	done = await model.Completed
	_check(done[2].is_empty() and FileAccess.file_exists(done[1]), "export")
	editor._close(false)
	await editor.closed
	editor.queue_free()
	await process_frame
	print("Editor UI checks: ", errors, " errors")
	quit(int(errors > 0))
