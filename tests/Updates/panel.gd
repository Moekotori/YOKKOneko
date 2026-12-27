extends SceneTree

class Sample extends Node:
	signal Checked(version: String, notes: String, bytes: int)
	signal Transferred(done: int, total: int)
	signal Prepared
	signal Failed(paused: bool, reason: String)
	var restarted := false

	func Initialize() -> String:
		return "1.0.0"

	func CheckNow() -> void:
		Checked.emit("1.2.0", "优化长条音符的判定反馈，修复切换皮肤后预览没有刷新的问题。", 483346)

	func DownloadUpdate() -> void:
		Transferred.emit(245760, 483346)

	func PauseTransfer() -> void:
		Failed.emit(true, "")

	func RestartUpdated() -> void:
		restarted = true

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var home: Control = load("res://pages/home/home.tscn").instantiate()
	root.add_child(home)
	var sample := Sample.new()
	root.add_child(sample)
	home.bind_updates(sample)
	var panel := home.get_node("Update")
	assert(panel.card.visible)
	panel.action.pressed.emit()
	assert(panel.meter.value > 0.5)
	var args := OS.get_cmdline_user_args()
	if not args.is_empty() and DisplayServer.get_name() != "headless":
		await create_timer(0.65).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(args[0])
	home.hide()
	assert(panel.action.text == "update.resume")
	home.show()
	panel.action.pressed.emit()
	sample.Prepared.emit()
	panel.action.pressed.emit()
	assert(sample.restarted)
	sample.Failed.emit(false, "issue.system.full")
	assert(panel.status.text == panel.tr("update.reason") % panel.tr("issue.system.full"))
	panel.action.pressed.emit()
	assert(panel.action.text == "update.get")
	print("Update panel OK")
	quit()
