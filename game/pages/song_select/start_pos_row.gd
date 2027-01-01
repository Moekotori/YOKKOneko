extends HBoxContainer

signal launch
signal rename(title: String)
signal remove

const UI := preload("res://pages/song_select/palette.gd")
var _selected := false
var _confirm := false
var _hover := UI.panel(Color("ffffff10"), 12)

func _ready() -> void:
	$Play.pressed.connect(launch.emit)
	$Play.draw.connect(_draw_play)
	$Play.mouse_entered.connect($Play.queue_redraw)
	$Play.mouse_exited.connect($Play.queue_redraw)
	$Rename.pressed.connect(_rename)
	$Remove.pressed.connect(_remove)
	$Name.text_submitted.connect(func(_text: String) -> void: _rename())
	$Name.gui_input.connect(_key)

func present(title: String, times: String, selected: bool, confirm: bool) -> void:
	_selected = selected
	_confirm = confirm
	$Play/Title.visible = not title.is_empty()
	$Play/Title.text = title
	$Play/Title.modulate = UI.PINK if selected else Color.WHITE
	$Play/Times.text = times
	$Play/Times.offset_top = 31 if title else 0
	$Play/Times.add_theme_font_size_override("font_size", 16 if title else 20)
	$Play/Times.modulate = UI.MUTED if title else (UI.PINK if selected else UI.LIGHT)
	$Play.accessibility_name = (title + " " + times).strip_edges()
	$Play.queue_redraw()
	_edit(false)

func _draw_play() -> void:
	if $Play.is_hovered():
		$Play.draw_style_box(_hover, Rect2(Vector2.ZERO, $Play.size))
	UI.icon($Play, "play", Vector2(24, $Play.size.y / 2), 18, UI.PINK if _selected else UI.LIGHT)

func _key(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and event.keycode == KEY_ESCAPE:
		$Name.accept_event()
		_edit(false)

func _edit(editing: bool) -> void:
	$Play.visible = not editing
	$Name.visible = editing
	$Rename.set_icon("check" if editing else "pen")
	$Rename.active = editing
	$Rename.tooltip_text = "startpos.save" if editing else "startpos.rename"
	$Remove.tooltip_text = "startpos.cancel" if editing else "startpos.remove"
	$Remove.active = _confirm and not editing
	$Remove.custom_minimum_size.x = 104 if $Remove.active else 54
	$Remove.set_caption("startpos.remove" if $Remove.active else "")
	if editing:
		$Name.text = $Play/Title.text
		$Name.grab_focus()
		$Name.select_all()

func _rename() -> void:
	if not $Name.visible:
		_edit(true)
		return
	var title: String = $Name.text.strip_edges()
	_edit(false)
	if title != $Play/Title.text:
		rename.emit(title)

func _remove() -> void:
	if $Name.visible:
		_edit(false)
	else:
		remove.emit()
