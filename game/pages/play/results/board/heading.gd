extends HBoxContainer
## A single result owns the estimate across layout edits and page switches.

var _source: RefCounted
var _requested := false
@onready var _title: Label = $Title
@onready var _line_width := size.x

func _ready() -> void:
	visibility_changed.connect(_request)
	$Dans.minimum_size_changed.connect(_fit)

func present(result: Dictionary) -> void:
	_title.text = str(result.get("title", "")).replace("\n", " ")
	_title.tooltip_text = _title.text
	var source: RefCounted = result.get("dan_source")
	if source != _source:
		clear()
		_source = source
		if _source:
			_source.Loaded.connect(_loaded)
			_request()
	_fit()

func _request() -> void:
	if _source and not _requested and is_visible_in_tree():
		_requested = true
		_source.Request()

func _loaded(levels: Dictionary) -> void:
	$Dans.present(levels)
	_fit()

func _fit() -> void:
	var width := _title.get_theme_font("font").get_string_size(_title.text,
			HORIZONTAL_ALIGNMENT_LEFT, -1, _title.get_theme_font_size("font_size")).x
	var available := _line_width
	if $Dans.visible:
		available -= $Dans.get_combined_minimum_size().x + get_theme_constant("separation")
	_title.custom_minimum_size.x = minf(ceilf(width) + 3, maxf(0, available))

func clear() -> void:
	if _source:
		_source.Loaded.disconnect(_loaded)
		_source.Cancel()
		_source = null
	_requested = false
	$Dans.hide()

func _exit_tree() -> void:
	clear()
