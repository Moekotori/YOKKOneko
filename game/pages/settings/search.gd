extends LineEdit
## The left icon follows focus. The native clear button owns the right edge.
@onready var _motion: CheckButton = %Motion
@onready var _icon: TextureRect = $Icon
@onready var _hint: Label = $Shortcut
var _focus: Tween
var _ring := StyleBoxFlat.new()
var _amount := 0.0:
	set(value):
		_amount = value
		_icon.rotation = -0.31 * (1.0 - value)
		_icon.self_modulate = get_theme_color("font_placeholder_color").lerp(get_theme_color("caret_color"), value)
		queue_redraw()

func _ready() -> void:
	_ring.draw_center = false
	_ring.set_corner_radius_all(18)
	_ring.set_border_width_all(2)
	focus_entered.connect(_update_focus)
	focus_exited.connect(_update_focus)
	visibility_changed.connect(_update_focus)
	_motion.toggled.connect(func(_active: bool): _update_focus())
	_update_focus()

func refresh_hint() -> void:
	_hint.visible = not OS.has_feature("mobile") and text.is_empty()

func _update_focus() -> void:
	if not is_instance_valid(_icon) or not is_instance_valid(_hint) or not is_instance_valid(_motion):
		return
	refresh_hint()
	if _focus:
		_focus.kill()
	var target := float(has_focus() and is_visible_in_tree())
	if not _motion.button_pressed or not is_visible_in_tree() or target == _amount:
		_amount = target
		return
	_focus = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_focus.tween_property(self, "_amount", target, 0.22 if target else 0.13)

func _draw() -> void:
	if _amount <= 0.0:
		return
	_ring.border_color = Color(get_theme_color("caret_color"), 0.38 * _amount)
	draw_style_box(_ring, Rect2(Vector2.ZERO, size))
