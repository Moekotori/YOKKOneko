extends SceneTree
## Use a temporary APPDATA. No audio device or chart scan is needed.
const Visuals := preload("res://app/play_visuals.gd")
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _capture(label: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://" + label + ".png")

func _run() -> void:
	if OS.get_environment("NEKO_ISOLATED_ROUND") != "1":
		printerr("Isolate APPDATA and set NEKO_ISOLATED_ROUND=1")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var fresh := Visuals.new()
	_check(fresh.storyboard and fresh.video and fresh.dim == 70 and fresh.menu_dim == 17, "visual defaults")
	var old := ConfigFile.new()
	old.set_value("display", "dim", 0.43)
	old.set_value("display", "storyboard", false)
	_check(old.save(Visuals.PATH) == OK, "write legacy profile")
	var prefs := Visuals.new(true)
	_check(not prefs.storyboard and not prefs.video and prefs.dim == 43 and prefs.menu_dim == 43, "legacy shared settings")

	var drawer := load("res://pages/settings/drawer.tscn").instantiate() as Control
	drawer.hide()
	drawer.visuals = prefs
	root.add_child(drawer)
	drawer.open(0.55, false, false, true, 0.68, 0.68, 0.55)
	var toggle: CheckButton = drawer.get_node("%Storyboard")
	var video: CheckButton = drawer.get_node("%BackgroundVideo")
	var slider: HSlider = drawer.get_node("%DimSlider")
	var level: LineEdit = drawer.get_node("%DimLevel")
	_check(not toggle.button_pressed and level.text == "43%", "settings reflect the saved state")
	drawer.search.text = "storyboard"
	drawer.list.refresh()
	_check(toggle.is_visible_in_tree() and not video.is_visible_in_tree() and not slider.is_visible_in_tree(), "storyboard search")
	drawer.search.text = "mp4"
	drawer.list.refresh()
	_check(video.is_visible_in_tree() and not toggle.is_visible_in_tree() and not video.button_pressed, "video search")
	video.button_pressed = true
	drawer.search.text = "background dim"
	drawer.list.refresh()
	_check(slider.is_visible_in_tree() and not toggle.is_visible_in_tree(), "dim search")
	drawer.list.show_all()
	await process_frame
	await process_frame
	drawer.list.navigate(1)
	level.grab_focus()
	level.text = "100"
	level.release_focus()
	_check(prefs.dim == 100 and level.text == "100%" and prefs.menu_dim == 43, "full gameplay dim")
	await _capture("drawer")
	drawer.close()
	var restored := Visuals.new(true)
	_check(restored.dim == 100 and not restored.storyboard and restored.video and restored.menu_dim == 43, "drawer save")

	var page := load("res://pages/play/play.tscn").instantiate() as Control
	page.visuals = prefs
	root.add_child(page)
	var picker := page.get_node("Select")
	picker.configure({"motion": false, "gain": 0.55, "muted": false})
	var display := picker.get_node("Popovers/Display")
	picker.get_node("Surface/Bars/Header/Display").pressed.emit()
	_check(display.visible and not display.get_node("Storyboard").active and display.get_node("Video").active and
		display.get_node("Value").text == "100%", "picker reads gameplay dim and toggle")
	await _capture("display")
	display.get_node("Slider").value = 0
	display.get_node("Storyboard").pressed.emit()
	display.get_node("Video").pressed.emit()
	display.get_node("MenuSlider").value = 29
	var tint: ShaderMaterial = picker.get_node("Tint").material
	_check(is_equal_approx(tint.get_shader_parameter("dim"), 0.29) and prefs.dim == 0, "separate menu dim")
	picker.popups.close()
	restored = Visuals.new(true)
	_check(restored.storyboard and not restored.video and restored.dim == 0 and restored.menu_dim == 29, "picker save")

	drawer.open(0.55, false, false, true, 0.68, 0.68, 0.55)
	_check(toggle.button_pressed and not video.button_pressed and slider.value == 0, "drawer reads picker changes")
	toggle.button_pressed = false
	slider.value = 88
	drawer.close()
	restored = Visuals.new(true)
	_check(not restored.storyboard and restored.dim == 88 and restored.menu_dim == 29, "drawer saves gameplay changes")
	picker.popups.toggle("Display")
	_check(not display.get_node("Storyboard").active and display.get_node("Value").text == "88%", "drawer to picker")
	picker.popups.close()
	drawer.open(0.55, false, false, true, 0.68, 0.68, 0.55)
	_check(not toggle.button_pressed and level.text == "88%", "reopen drawer")
	toggle.get_node("Restore").pressed.emit()
	_check(prefs.storyboard and not prefs.video, "reset storyboard independently")
	video.get_node("Restore").pressed.emit()
	drawer.get_node("%DimRow/Restore").pressed.emit()
	_check(prefs.storyboard and prefs.video and prefs.dim == Visuals.DEFAULT_DIM and prefs.menu_dim == 29, "individual resets")
	drawer.close()
	page.queue_free()
	drawer.queue_free()
	await process_frame
	print("Gameplay visuals: %d errors" % _errors)
	quit(int(_errors != 0))
