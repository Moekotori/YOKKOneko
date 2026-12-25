extends Node

const PATH := "user://play-visuals.cfg"
var _panel: Control
var _dirty := false
var _config := ConfigFile.new()

func bind(panel: Control) -> void:
	_panel = panel
	if _config.load(PATH) == OK:
		var dim: Variant = _config.get_value("display", "dim", _panel.background_dim())
		if not (dim is float or dim is int) or not is_finite(float(dim)):
			dim = _panel.background_dim()
		_panel.set_visuals(_config.get_value("display", "storyboard", true) != false, float(dim))
	_panel.storyboard_changed.connect(_changed)
	_panel.dim_changed.connect(_changed)
	_panel.hidden.connect(save)

func _changed(_value: Variant) -> void:
	_dirty = true

func save() -> void:
	if not _dirty or not is_instance_valid(_panel):
		return
	_config.set_value("display", "storyboard", _panel.storyboard)
	_config.set_value("display", "dim", _panel.background_dim())
	_dirty = _config.save(PATH) != OK

func _exit_tree() -> void:
	save()
