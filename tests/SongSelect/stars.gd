extends SceneTree
## Isolated bundled maps, real catalog and Mod picker, no audio device.

var _page: Control
var _select: Control
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		push_error(label)
		_errors += 1

func _wait_for(system: String) -> void:
	var end := Time.get_ticks_msec() + 2200
	while Time.get_ticks_msec() < end:
		if not _select._busy() and _select._chart.get("star_system", "") == system:
			return
		await process_frame
	_check(false, "Missing rating " + system)

func _capture(name: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://" + name + ".png")

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND"):
		push_error("Run with temporary APPDATA and NEKO_ISOLATED_ROUND=1")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	_page = preload("res://pages/play/play.tscn").instantiate()
	root.add_child(_page)
	_select = _page.get_node("Select")
	var catalog := _page.get_node("Catalog")
	var studio := _page.get_node("Studio")
	var header := _select.get_node("Surface/Bars/Header/Rating")
	_page._sync_stars()
	_select.bind(catalog, null, "@builtin")
	await _wait_for("Sunny")
	if _errors:
		quit(1)
		return
	_check(_select._chart.unit == "star" and is_equal_approx(_select._chart.level, 0.67), "Blue Signal 4K")
	_check(header.visible and header.caption == "Sunny 0.67", "default label")
	await _capture("stars")
	_select._difficulty(1)
	await _wait_for("Sunny")
	_check(is_equal_approx(_select._chart.level, 0.88), "Blue Signal 7K")
	_select._difficulty(0)
	_page.get_node("Mods").set_playback_rate(1.5)
	await _wait_for("Sunny")
	_check(header.caption == "Sunny 0.87", "DT refresh")
	_select._studio()
	_check(studio._controls.stars.selected == 0, "default picker")
	await _capture("star-picker")
	studio._controls.stars.select(1)
	studio._apply(false)
	await _wait_for("Neko")
	_check(header.caption.begins_with("Neko "), "legacy label")
	var tuning := preload("res://app/play_tuning.gd")
	_check(tuning.new().value("stars") == 1, "persisted choice")
	_select._studio()
	studio._reset()
	studio._apply(false)
	await _wait_for("Sunny")
	_check(tuning.new().value("stars") == 0 and header.caption == "Sunny 0.87", "reset to Rebirth")
	_select.bars.query.text = "keys=4 sr=0.87"
	_select._filter()
	await _wait_for("Sunny")
	_check(_select._count == 1 and _select._chart.keys == 4, "star filter uses active Mods")
	_select.bars.query.text = ""
	_select._filter()
	await _wait_for("Sunny")
	_page.get_node("Mods").set_playback_rate(0.75)
	_page.get_node("Mods").set_playback_rate(1.0)
	await _wait_for("Sunny")
	_select._difficulty(1)
	_select._difficulty(0)
	await _wait_for("Sunny")
	_check(header.caption == "Sunny 0.67", "discard stale speed and difficulty changes")
	_page.queue_free()
	await process_frame
	print("Star selection checks: ", _errors, " errors")
	quit(int(_errors != 0))
