extends SceneTree
## Run in a fresh temporary APPDATA. Never replace the player's profile.

const DEMO := preload("res://dev/song_select_preview.tscn")
const PlayerName := preload("res://app/player_name.gd")
const FILE := "user://player-avatar.png"
const NICKNAME := "霜夜 Yuki"
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		push_error(label)
		_errors += 1

func _idle(picker: Control) -> void:
	var deadline := Time.get_ticks_msec() + 2000
	while picker.get_node("Pick").disabled and Time.get_ticks_msec() < deadline:
		await process_frame
	_check(not picker.get_node("Pick").disabled, "Avatar update completed")

func _open() -> Node:
	var demo := DEMO.instantiate()
	root.add_child(demo)
	var page := demo.get_node("Select")
	page.configure({"gain": 0.0, "muted": true, "motion": false})
	await process_frame
	var button: Button = page.bars.get_node("Header/Profile")
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = button.get_global_rect().get_center()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		root.push_input(event, true)
	var picker := demo.find_child("AvatarPicker", true, false) as Control
	await _idle(picker)
	_check(picker.is_visible_in_tree() and not page.can_process(), "Clicking the header opens avatar controls")
	return demo

func _fill(input: LineEdit, value: String) -> void:
	input.text = value
	input.text_changed.emit(input.text)

func _edit_name(demo: Node) -> void:
	var editor := demo.find_child("NameEditor", true, false)
	var input: LineEdit = editor.get_node("Input")
	var save: Button = editor.get_node("Save")
	var scores := demo.get_node("Select/Surface/Details/Scores")
	_check(scores._views[0].get_node("Player").text == scores.tr("profile.player"), "Default local name")
	input.grab_focus()
	_fill(input, "   ")
	_check(save.disabled, "Whitespace cannot replace a nickname")
	_fill(input, "  " + NICKNAME + "  ")
	_check(not save.disabled, "A nickname can be saved")
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = KEY_ENTER
		event.pressed = down
		root.push_input(event, true)
	_check(input.text == NICKNAME and save.disabled, "Enter saves and trims the nickname")
	for view in scores._views:
		_check(view.get_node("Player").text == NICKNAME, "All local plays, including the best, show the nickname")
	scores.sort_scores(true)
	scores.scroll(1)
	_check(scores._views[1].get_node("Player").text == NICKNAME, "Reused rows keep the nickname")
	var nickname: Label = demo.get_node("Select/Surface/Bars/Header/Profile/Nickname")
	_check(nickname.text == NICKNAME, "Changing the nickname updates the player plate")
	var profile: Control = nickname.get_parent()
	var all_tab: Control = demo.get_node("Select/Surface/Bars/Header/All")
	var gap := all_tab.position.x - profile.get_rect().end.x
	_check(gap >= 0 and gap <= 16, "Library tabs sit next to the visible profile")
	_fill(input, "select.personal_best")
	save.pressed.emit()
	_check(is_equal_approx(all_tab.position.x - profile.get_rect().end.x, gap),
			"Renaming the player shifts the tabs with the profile")
	_check(nickname.text == "select.personal_best" and not nickname.can_auto_translate(),
			"Player names remain literal on the plate")
	var label: Label = scores._views[0].get_node("Player")
	_check(label.text == "select.personal_best" and label.position.x + label.size.x < 269,
			"Save updates the existing label without extending into combo")
	scores._highlight(0)
	_check(scores.tooltip_text.begins_with(label.text), "Tooltip includes the full nickname")
	_fill(input, NICKNAME)
	save.pressed.emit()
	_fill(input, "discard")
	demo.get_node("Profile/View").close()
	_check(input.text == NICKNAME, "Closing discards unsaved changes")

func _run() -> void:
	var isolated := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").trim_suffix("/")
	if isolated.is_empty() or not ProjectSettings.globalize_path(FILE).begins_with(isolated + "/") \
			or FileAccess.file_exists(FILE) or FileAccess.file_exists(PlayerName.PATH):
		printerr("Use an empty temporary APPDATA and set NEKO_ISOLATED_LIBRARY to the same path.")
		quit(1)
		return
	var demo := await _open()
	var picker := demo.find_child("AvatarPicker", true, false)
	var header := demo.get_node("Select/Surface/Bars/Header/Profile/Avatar") as TextureRect
	var original := header.texture
	var image := Image.create(640, 320, false, Image.FORMAT_RGB8)
	image.fill(Color.RED)
	image.fill_rect(Rect2i(160, 0, 320, 320), Color.BLUE)
	var path := ProjectSettings.globalize_path("user://test-portrait.png")
	_check(image.save_png(path) == OK, "Write test image")
	picker.get_node("Choose").file_selected.emit(path)
	await _idle(picker)
	_check(header.texture != original and header.texture.get_size() == Vector2(256, 256)
			and header.texture.get_image().get_pixel(1, 1).b > 0.95, "Center crop reaches the header")
	var row := demo.get_node("Select/Surface/Details/Scores")._views[0] as Control
	_check(row.get_node("Surface").material.get_shader_parameter("portrait") == header.texture,
			"Local scores share the same avatar")
	_edit_name(demo)
	DirAccess.remove_absolute(path)
	demo.free()
	demo = await _open()
	picker = demo.find_child("AvatarPicker", true, false)
	header = demo.get_node("Select/Surface/Bars/Header/Profile/Avatar")
	row = demo.get_node("Select/Surface/Details/Scores")._views[0]
	_check(row.get_node("Player").text == NICKNAME and demo.find_child("NameEditor", true, false).get_node("Input").text == NICKNAME,
			"Both the profile and earlier scores restore the saved nickname")
	_check(header.texture.get_size() == Vector2(256, 256) and picker.get_node("Reset").visible,
			"Stored portrait survives scene recreation and removal of the original")
	picker.get_node("Reset").pressed.emit()
	await _idle(picker)
	_check(not FileAccess.file_exists(FILE) and header.texture == original, "Reset restores the bundled portrait")
	demo.get_node("Profile/View").close()
	_check(demo.get_node("Select").can_process(), "Closing the profile releases song select")
	demo.free()
	print("Local profile checks: %d errors" % _errors)
	quit(int(_errors != 0))
