extends PanelContainer

signal selected(index: int)
var _items: Array[Button] = []

func bind(tabs: HBoxContainer, edited: Button) -> void:
	for source: Button in tabs.get_children() + [edited]:
		var button := Button.new()
		button.text = source.text
		button.icon = source.icon
		button.tooltip_text = source.tooltip_text
		button.alignment = HORIZONTAL_ALIGNMENT_LEFT
		button.toggle_mode = true
		button.clip_text = true
		button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
		button.pressed.connect(selected.emit.bind(_items.size()))
		_items.append(button)
		%Items.add_child(button)

func choose(index: int) -> void:
	for i in _items.size():
		_items[i].set_pressed_no_signal(i == index)

func apply(art: Dictionary) -> void:
	var cfg: Dictionary = art.options_layout
	var panel := StyleBoxFlat.new()
	panel.bg_color = art.option_side
	panel.set_corner_radius_all(int(cfg["Layout.CornerRadius"]))
	panel.set_content_margin_all(12)
	add_theme_stylebox_override("panel", panel)
	var active := StyleBoxFlat.new()
	active.bg_color = art.option_selected
	active.set_corner_radius_all(int(cfg["Layout.CornerRadius"]))
	active.set_content_margin_all(6)
	var hover := active.duplicate() as StyleBoxFlat
	hover.bg_color = Color(art.option_selected, 0.5)
	var idle := active.duplicate() as StyleBoxFlat
	idle.bg_color = Color.TRANSPARENT
	for button in _items:
		button.custom_minimum_size.y = cfg["Sidebar.ButtonSize"]
		button.add_theme_constant_override("icon_max_width", 26)
		button.add_theme_constant_override("h_separation", 14)
		button.add_theme_font_size_override("font_size", 22)
		for key in ["font_color", "font_hover_color", "font_pressed_color", "font_focus_color"]:
			button.add_theme_color_override(key, art.option_text)
		button.add_theme_stylebox_override("normal", idle)
		button.add_theme_stylebox_override("pressed", active)
		button.add_theme_stylebox_override("hover_pressed", active)
		button.add_theme_stylebox_override("hover", hover)
