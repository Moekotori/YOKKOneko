extends Panel

signal menu_dim_changed(value: float)
signal motion_requested
signal view_requested

const Visuals := preload("res://app/play_visuals.gd")
var visuals := Visuals.new()
var cover_source: Callable
@onready var _preview: TextureRect = $Artwork/Preview

func _ready() -> void:
	$MenuSlider.max_value = Visuals.MENU_MAX
	$Slider.value_changed.connect(_dim)
	$MenuSlider.value_changed.connect(_menu_dim)
	$Storyboard.pressed.connect(_storyboard)
	$Video.pressed.connect(_video)
	$Motion.pressed.connect(motion_requested.emit)
	$Artwork.pressed.connect(view_requested.emit)
	_preview.resized.connect(_size_preview)
	_size_preview()
	visibility_changed.connect(refresh_cover)
	refresh()

func _size_preview() -> void:
	_preview.material.set_shader_parameter("extent", _preview.size)

func refresh_cover() -> void:
	# Borrow the resolved background only while open, including late cover loads.
	_preview.texture = cover_source.call() if is_visible_in_tree() and cover_source.is_valid() else null

func set_motion(enabled: bool) -> void:
	$Motion.sync(enabled)

func set_art_key(key: String) -> void:
	$Artwork.tooltip_text = tr("select.art") % key

func refresh() -> void:
	$Storyboard.sync(visuals.storyboard)
	$Video.sync(visuals.video)
	$Slider.set_value_no_signal(visuals.dim)
	$Value.text = "%d%%" % visuals.dim
	$MenuSlider.set_value_no_signal(visuals.menu_dim)
	$MenuValue.text = "%d%%" % visuals.menu_dim

func _dim(value: float) -> void:
	visuals.set_gameplay(visuals.storyboard, roundi(value))
	$Value.text = "%d%%" % visuals.dim

func _menu_dim(value: float) -> void:
	visuals.set_menu_dim(roundi(value))
	$MenuValue.text = "%d%%" % visuals.menu_dim
	menu_dim_changed.emit(visuals.menu_dim / 100.0)

func _storyboard() -> void:
	visuals.set_gameplay(not visuals.storyboard, visuals.dim)
	$Storyboard.sync(visuals.storyboard)

func _video() -> void:
	visuals.set_video(not visuals.video)
	$Video.sync(visuals.video)
