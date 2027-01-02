extends SceneTree
## Isolated local inputs with a public test password. Never use a player profile.

var page: Node
var deadline: int

func _initialize() -> void:
	_run.call_deferred()

func _wait(ready: Callable, reason: String) -> bool:
	while not ready.call() and Time.get_ticks_msec() < deadline:
		await process_frame
	if ready.call():
		return true
	push_error(reason)
	quit(1)
	return false

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_DAN").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Use an isolated APPDATA and NEKO_ISOLATED_DAN")
		quit(1)
		return
	TranslationServer.set_locale("zh_CN")
	var audio := load("res://app/WindowsAudio.cs").new() as Node
	root.add_child(audio)
	audio.SetGain(0)
	page = load("res://pages/play/play.tscn").instantiate()
	root.add_child(page)
	var base := ProjectSettings.globalize_path("res://../tests/Dans/fixtures").simplify_path()
	page.open(audio, {"mode":0,"id":"","hz":48000,"frames":0}, {}, base.path_join("mixed.rar"))
	var select := page.get_node("Select")
	var catalog := page.get_node("Catalog")
	var prompt := page.get_node("ArchivePassword") as ConfirmationDialog
	var entry := prompt.get_node("Form/Password") as LineEdit
	deadline = Time.get_ticks_msec() + 7000
	if not await _wait(func(): return not select._busy() and select._chart.has("index"), "initial source"): return
	var sources: PackedStringArray = catalog.Folders()
	root.files_dropped.emit(PackedStringArray([base.path_join("secure.zip")]))
	if not await _wait(func(): return prompt.visible and entry.secret and entry.has_focus(), "ZIP prompt"): return
	prompt.canceled.emit()
	if not await _wait(func(): return not prompt.visible and not select._busy(), "cancel"): return
	if catalog.Folders() != sources:
		push_error("Cancel replaced library")
		quit(1)
		return
	select.dan_requested.emit(-1, false)
	var dan := page.get_node("Dan")
	if not await _wait(func(): return dan.visible and not dan.get_node("Frame/Import").disabled, "courses"): return
	root.files_dropped.emit(PackedStringArray([base.path_join("locked.7z.004"), base.path_join("locked.7z.001")]))
	if not await _wait(func(): return prompt.visible and entry.has_focus(), "7z prompt"): return
	entry.text = "wrong"
	entry.text_submitted.emit(entry.text)
	if not await _wait(func(): return prompt.visible and prompt.get_node("Form/Hint").text == "archive.retry", "password retry"): return
	if not entry.text.is_empty() or not prompt.get_node("Form/Package").text.contains("locked.7z"):
		push_error("Wrong password was retained or filename lost")
		quit(1)
		return
	if "--capture" in OS.get_cmdline_user_args():
		await create_timer(0.35).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://bms-password.png")
	entry.text = "test-123"
	entry.text_submitted.emit(entry.text)
	if not await _wait(func(): return not prompt.visible and not dan._importing and catalog.DropAccepted, "7z unlock"): return
	if catalog.Folders().size() != sources.size() + 1 or not entry.text.is_empty():
		push_error("Unexpected volume count or uncleared field")
		quit(1)
		return
	print("Archive prompt cancellation, retry, unlock and volume deduplication passed")
	page.queue_free()
	await process_frame
	quit(0)
