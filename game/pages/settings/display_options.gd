extends Control
## Both dropdowns reflect the live window, including native maximize and resize.
const DisplaySettings := preload("res://app/display_settings.gd")
@onready var _mode: OptionButton = %WindowMode
@onready var _resolution: OptionButton = %ResolutionChoice
var _display: DisplaySettings

func bind(display: DisplaySettings) -> void:
	if OS.has_feature("mobile"):
		return
	_display = display
	_mode.add_item("settings.windowed", Window.MODE_WINDOWED)
	_mode.add_item("settings.maximized", Window.MODE_MAXIMIZED)
	_mode.add_item("settings.borderless", DisplaySettings.BORDERLESS)
	_mode.add_item("settings.fullscreen", Window.MODE_FULLSCREEN)
	_mode.item_selected.connect(func(index: int): display.select_mode(_mode.get_item_id(index)))
	_resolution.item_selected.connect(func(index: int):
		display.select_resolution(_resolution.get_item_metadata(index))
	)
	%Scroll.register_reset(self, display.select_mode.bind(display.default_mode()))
	%Scroll.register_reset(%ResolutionRow, display.select_resolution.bind(Vector2i.ZERO))
	display.changed.connect(func():
		if %Scroll.is_visible_in_tree():
			sync()
	)

func popup_open() -> bool:
	return _mode.get_popup().visible or _resolution.get_popup().visible

func sync() -> void:
	if not _display:
		return
	var mode := _display.mode()
	if mode == Window.MODE_MINIMIZED:
		return
	var windowed := mode == Window.MODE_WINDOWED
	_mode.select(_mode.get_item_index(mode))
	%Scroll.changed(self, mode != _display.default_mode())
	var label := "settings.resolution" if windowed or mode == DisplaySettings.BORDERLESS else "settings.render_resolution"
	%ResolutionRow/Label.text = label
	_resolution.accessibility_name = label
	var current := _display.resolution()
	var automatic := _display.automatic_size()
	var sizes := _display.choices()
	_resolution.clear()
	if not windowed:
		_resolution.add_item(tr("settings.auto_resolution") % [automatic.x, automatic.y])
		_resolution.set_item_metadata(0, Vector2i.ZERO)
	elif current not in sizes:
		sizes.append(current)
	for pixels in sizes:
		_resolution.add_item("%d × %d" % [pixels.x, pixels.y])
		var index := _resolution.item_count - 1
		_resolution.set_item_metadata(index, pixels)
		if current == pixels:
			_resolution.select(index)
	%Scroll.changed(%ResolutionRow, current != (automatic if windowed else Vector2i.ZERO))
