extends ColorRect
## The embedded modal keeps keyboard and touch input out of the underlying drawer.
const PageTurn := preload("res://components/transitions/page_turn.gd")
@onready var _window := get_window()
@onready var _host := _window.get_parent().get_viewport()
var _reveal: Tween

func _ready() -> void:
	_host.size_changed.connect(_fit)
	_window.visibility_changed.connect(_visibility)
	for field: OptionButton in [%Device, %Rate, %Frames]:
		field.get_popup().visibility_changed.connect(_position_menu.bind(field))

func _position_menu(field: OptionButton) -> void:
	var menu := field.get_popup()
	if not menu.visible:
		return
	# Leave the release point outside the menu even when the default placement
	# would push the first row back over the button.
	var bounds := field.get_global_rect()
	var above := floori(bounds.position.y)
	var below := _window.size.y - ceili(bounds.end.y)
	menu.size.y = mini(menu.size.y, maxi(above, below))
	menu.position.y = ceili(bounds.end.y) if below >= menu.size.y else above - menu.size.y

func present(motion: bool, over_settings: bool) -> void:
	self_modulate.a = 0.0 if over_settings else 1.0
	if _window.visible:
		return
	_window.popup(Rect2i(Vector2i.ZERO, Vector2i(_host.get_visible_rect().size)))
	_fit()
	%Scroll.scroll_vertical = 0
	if motion:
		_reveal = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_reveal.tween_property(%Content, "position:x", 0.0, 0.2).from(28.0)
		_reveal.tween_property(%Content, "modulate:a", 1.0, 0.15).from(0.0)

func _visibility() -> void:
	if not _window.visible and _reveal:
		if _window.is_embedded():
			PageTurn.dissolve(_host, true)
		_reveal.kill()
		_reveal = null
		%Content.position.x = 0.0
		%Content.modulate.a = 1.0

func _fit() -> void:
	if not _window.visible:
		return
	_window.position = Vector2i.ZERO
	_window.size = Vector2i(_host.get_visible_rect().size)
	if OS.has_feature("mobile"):
		var screen := DisplayServer.screen_get_size()
		var safe := DisplayServer.get_display_safe_area().intersection(Rect2i(Vector2i.ZERO, screen))
		if safe.has_area():
			var units := Vector2(_window.size) / Vector2(screen)
			$Drawer.position.x = safe.position.x * units.x
			%Content.offset_top = safe.position.y * units.y
			%Content.offset_bottom = (safe.end.y - screen.y) * units.y

func _gui_input(event: InputEvent) -> void:
	if (event is InputEventScreenTouch or
			(event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT)) and event.pressed:
		accept_event()
		_window.hide()

func _unhandled_key_input(event: InputEvent) -> void:
	if event.is_action_pressed("ui_cancel"):
		_window.set_input_as_handled()
		_window.hide()
