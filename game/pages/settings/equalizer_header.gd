extends Button
## The three bands stay in the drawer's normal search and keyboard order.
@onready var bands: Array[Control] = [%EqBass, %EqMid, %EqTreble]
var _restore: Button

func _ready() -> void:
	$Arrow.modulate = get_theme_color("icon_normal_color")
	toggled.connect(_expand)

func bind_reset(action: Callable) -> void:
	_restore = %Scroll.make_restore(self, action)
	_restore.tooltip_text = "audio.reset_eq"
	_restore.accessibility_name = "audio.reset_eq"

func set_filtering(filtering: bool) -> void:
	# Search owns row visibility temporarily. Keep the user's fold state.
	disabled = filtering
	$Arrow.visible = not filtering

func _expand(expanded: bool) -> void:
	$Arrow.rotation_degrees = 90.0 if expanded else 0.0
	for band in bands:
		band.visible = expanded

func sync(bass: int, mid: int, treble: int) -> void:
	$Summary.text = "%d  /  %d  /  %d dB" % [bass, mid, treble]
	_restore.visible = bass != 0 or mid != 0 or treble != 0
