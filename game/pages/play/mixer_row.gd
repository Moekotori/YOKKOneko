extends HBoxContainer
## One channel strip. Keep drag feedback local until the chosen commit point.
signal mute_requested
signal edited(percent: int)

@export var caption := ""
@export var icon := ""
@onready var title: Label = $Title
@onready var slider: HSlider = $Slider
var _baseline: int
var _dragging := false
var _shortcut := ""

func _ready() -> void:
	title.text = caption
	slider.accessibility_name = caption
	$Mute.set_icon(icon)
	$Mute.pressed.connect(mute_requested.emit)
	$Reset.pressed.connect(func() -> void: slider.value = _baseline)
	slider.value_changed.connect(_changed)

func use_compact_layout() -> void:
	var target := Vector2(44, 48) if OS.has_feature("mobile") else Vector2(30, 36)
	add_theme_constant_override("separation", 3)
	$Mute.custom_minimum_size = target
	$Mute.pixels = 20
	title.add_theme_font_size_override("font_size", 15)
	slider.custom_minimum_size.y = target.y
	$Value.custom_minimum_size.x = 44
	$Value.add_theme_font_size_override("font_size", 16)
	$Reset.custom_minimum_size = target
	$Reset.add_theme_stylebox_override("normal", StyleBoxEmpty.new())
	$Reset.add_theme_constant_override("icon_max_width", 18)

func configure(baseline: int, live := false) -> void:
	_baseline = baseline
	if not live:
		slider.drag_started.connect(func() -> void: _dragging = true)
		slider.drag_ended.connect(_release)
		hidden.connect(_release.bind(true))
	_hints()

func display(percent: int, muted: bool, motion: bool) -> void:
	$Mute.motion = motion
	slider.set_value_no_signal(percent)
	_readout(percent, muted)

func set_shortcut(key: String) -> void:
	_shortcut = key
	_hints()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_hints()

func _hints() -> void:
	var prefix := tr(caption) + " · "
	$Mute.accessibility_name = prefix + tr("settings.unmute" if $Mute.active else "settings.mute")
	$Mute.tooltip_text = $Mute.accessibility_name + ("\t" + _shortcut if _shortcut else "")
	$Reset.accessibility_name = prefix + tr("studio.reset")
	$Reset.tooltip_text = $Reset.accessibility_name + "  %d%%" % _baseline

func _readout(percent: int, muted := false) -> void:
	var silent := muted or percent == 0
	if $Mute.active != silent:
		$Mute.active = silent
		$Mute.set_icon("mute" if silent else icon)
		_hints()
	slider.modulate.a = 0.5 if silent else 1.0
	$Value.text = "%d%%" % percent
	$Value.modulate.a = 0.55 if silent else 1.0
	$Reset.disabled = percent == _baseline

func _changed(percent: float) -> void:
	_readout(roundi(percent))
	if not _dragging:
		edited.emit(roundi(percent))

func _release(moved: bool) -> void:
	if not _dragging:
		return
	_dragging = false
	if moved:
		edited.emit(roundi(slider.value))
