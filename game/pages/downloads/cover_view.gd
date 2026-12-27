extends ColorRect
## Show the complete cover using the existing texture, with a single return target.
const PageTurn := preload("res://components/transitions/page_turn.gd")
var _previous: Control
var _fade: Tween

func _ready() -> void:
	$ExitView.pressed.connect(close)
	$Cover.draw.connect(func() -> void:
		$Cover.draw_circle($ExitView.position + $ExitView.size / 2, 35, Color("12132bd6")))

func open(texture: Texture2D, motion: bool) -> void:
	if texture == null:
		return
	_previous = get_viewport().gui_get_focus_owner()
	$Cover.texture = texture
	$ExitView.motion = motion
	show()
	$ExitView.grab_focus()
	if motion:
		_fade = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_fade.tween_property(self, "modulate:a", 1.0, 0.16).from(0.0)

func close() -> void:
	if not visible:
		return
	if _fade:
		_fade.kill()
	if is_visible_in_tree():
		PageTurn.dissolve(self, $ExitView.motion)
	modulate.a = 1.0
	hide()
	$Cover.texture = null
	if is_instance_valid(_previous) and _previous.is_visible_in_tree():
		_previous.grab_focus()
	_previous = null

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and not event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		close()
