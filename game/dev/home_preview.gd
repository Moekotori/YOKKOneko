extends Node

var _tools: PanelContainer
var _list: VBoxContainer
var _sliders: Array[HSlider]
var _defaults: Array[float]
var _font_button: Button
var _initial_style: int

func _ready() -> void:
	_make_tools()
	var args := OS.get_cmdline_user_args()
	if "--style" in args:
		_set_style(int(args[args.find("--style") + 1]))
	if "--capture" in args:
		if "--lab" in args:
			_tools.show()
		await get_tree().create_timer(1.52).timeout
		await RenderingServer.frame_post_draw
		var image := get_viewport().get_texture().get_image()
		print("Home capture ", image.get_size())
		var save := image.save_png("res://../.tools/home.png")
		get_tree().quit(save)

func _make_tools() -> void:
	_tools = PanelContainer.new()
	_tools.theme = $Home.theme
	var bg := StyleBoxFlat.new()
	bg.bg_color = Color("#fffffffa")
	bg.shadow_size = 16
	bg.shadow_color = Color("#0c2c7038")
	bg.set_corner_radius_all(24)
	bg.set_content_margin_all(24)
	_tools.add_theme_stylebox_override("panel", bg)
	add_child(_tools)
	_list = VBoxContainer.new()
	_list.custom_minimum_size.x = 390
	_list.add_theme_constant_override("separation", 12)
	_tools.add_child(_list)
	var title := Label.new()
	title.text = "lab.home"
	title.mouse_filter = Control.MOUSE_FILTER_STOP
	title.mouse_default_cursor_shape = Control.CURSOR_MOVE
	title.gui_input.connect(_drag)
	_list.add_child(title)
	_initial_style = $Home/Menu.type_style
	_font_button = _command("", _cycle_type)
	_set_style(_initial_style)
	_slider("lab.mascot", "mascot_size", 40, 100)
	_slider("lab.menu", "menu_size", 80, 108)
	_slider("lab.duration", "reveal_seconds", 0, 100)
	_command("lab.replay", $Home.replay)
	_command("lab.reset", _reset)
	_command("lab.close", _tools.hide)
	_tools.hide()
	_tools.set_anchors_and_offsets_preset(Control.PRESET_CENTER)

func _drag(event: InputEvent) -> void:
	if event is InputEventMouseMotion and event.button_mask & MOUSE_BUTTON_MASK_LEFT:
		_tools.position = (_tools.position + event.relative).clamp(Vector2.ZERO, $Home.size - _tools.size)

func _cycle_type() -> void:
	_set_style(($Home/Menu.type_style + 1) % 3)

func _set_style(index: int) -> void:
	index = clampi(index, 0, 2)
	$Home/Menu.apply_type(index)
	_font_button.text = ["lab.audiowide", "lab.serif", "lab.outfit"][index]

func _command(title: String, action: Callable) -> Button:
	var button := Button.new()
	button.text = title
	button.custom_minimum_size.y = 54
	for state in ["normal","pressed","hover"]:
		var bg := StyleBoxFlat.new()
		bg.bg_color = Color("#e5f1ff") if state == "normal" else Color("#236be8")
		bg.set_corner_radius_all(10)
		button.add_theme_stylebox_override(state, bg)
	button.pressed.connect(action)
	_list.add_child(button)
	return button

func _slider(title: String, field: String, low: int, high: int) -> void:
	var row := HBoxContainer.new()
	_list.add_child(row)
	var label := Label.new()
	label.text = title
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(label)
	var readout := Label.new()
	row.add_child(readout)
	var slider := HSlider.new()
	slider.min_value = low
	slider.max_value = high
	slider.custom_minimum_size.y = 42
	_list.add_child(slider)
	var update := func(percent: float):
		var value := percent / 100.0
		$Home.set(field, value)
		readout.text = "%.2f s" % value if field == "reveal_seconds" else "%d%%" % percent
		$Home.layout_home()
	slider.value = round($Home.get(field) * 100)
	slider.value_changed.connect(update)
	update.call(slider.value)
	_sliders.append(slider)
	_defaults.append(slider.value)

func _reset() -> void:
	_set_style(_initial_style)
	for i in _sliders.size():
		_sliders[i].value = _defaults[i]
	$Home.replay()

func _input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		match event.keycode:
			KEY_F1: _tools.visible = not _tools.visible
			KEY_F4: $Home.replay()
			KEY_F8: _cycle_type()
			KEY_ESCAPE:
				if not _tools.visible:
					return
				_tools.hide()
			KEY_F2: $Home.get_node("Desk/Mascot").react()
			KEY_F3: $Home.get_node("Desk").visible = not $Home.get_node("Desk").visible
			_: return
		get_viewport().set_input_as_handled()
