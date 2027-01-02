extends ColorRect

signal picked(id: String)
signal visibility_requested(id: String)
signal restore_requested
signal duplicate_requested
signal remove_requested(id: String)
signal image_requested(path: String)
signal began
signal adjusted(property: String, value: Variant)
signal coordinate(axis: int, value: float)
signal ended

const Profiles := preload("res://app/hud_profiles.gd")
const Draft := preload("res://pages/play/hud/draft.gd")
const ROW := preload("res://pages/play/hud/item.tscn")
const NOTES := {"Health": "hud.health_hint", "Difference": "hud.difference_hint", "Ceiling": "hud.ceiling_hint"}
const HINTS := {"PP": "hud.pp_hint", "UR": "hud.ur_hint", "CPS": "hud.cps_hint",
	"Flow": "hud.flow_hint", "Text": "hud.text_hint", "Image": "hud.image_hint",
	"DanMeter": "hud.dan_meter_hint", "Target": "hud.target_hint", "Curve": "hud.curve_hint", "Load": "hud.load_hint",
	"Bias": "hud.bias_hint", "Run": "hud.run_hint"}
var _rows := {}
var _page := 0
var _motion := false
var _syncing := false
var _dragging := false
var _selected := ""
@onready var _sliders := {"scale": $Edit/Scale, "width": $Edit/Width, "height": $Edit/Height, "opacity": $Edit/Opacity}
@onready var _axes := [$Edit/X, $Edit/Y]

const Reveal := preload("res://components/motion/reveal.gd")
@onready var _list_in := Reveal.new($List)
@onready var _tokens_in := Reveal.new($Tokens)

func _ready() -> void:
	for id: String in Profiles.ITEMS:
		_add(id)
	$PlayArea.pressed.connect(picked.emit.bind(Profiles.AREA))
	for i in $Tabs.get_child_count():
		$Tabs.get_child(i).pressed.connect(_tab.bind(i))
	_tab(0)
	$Appearance.tokens_requested.connect(_tokens)
	$Tokens.chosen.connect(_insert)
	$Appearance.began.connect(began.emit)
	$Appearance.adjusted.connect(adjusted.emit)
	$Appearance.ended.connect(ended.emit)
	$Appearance.duplicate_requested.connect(duplicate_requested.emit)
	$Appearance.image_requested.connect(image_requested.emit)
	for axis in 2:
		var spin: SpinBox = _axes[axis]
		spin.get_line_edit().theme_type_variation = &"Value"
		spin.value_changed.connect(_coordinate.bind(axis))
	for property: String in _sliders:
		var slider: HSlider = _sliders[property]
		slider.get_node("Title").text = "hud." + property
		slider.min_value = Profiles.MIN_OPACITY if property == "opacity" else Profiles.MIN_SCALE
		if property in ["width", "height"]:
			slider.max_value = Profiles.AREA_MAX
		slider.drag_started.connect(_start_drag)
		slider.drag_ended.connect(_finish_drag.unbind(1))
		slider.value_changed.connect(_slide.bind(property))
	$Edit/Reset.pressed.connect(restore_requested.emit)
	$Edit/Source/Skin.pressed.connect(_option.bind(false, "builtin"))
	$Edit/Source/Builtin.pressed.connect(_option.bind(true, "builtin"))
	$Edit/ShowMs.toggled.connect(_option.bind("show_ms"))
	for title: String in Profiles.CURVES:
		$Edit/Metric.add_item(title)
	$Edit/Metric.item_selected.connect(func(metric: int) -> void:
		began.emit()
		adjusted.emit("metric", metric)
		ended.emit())
	$Edit/Colors.began.connect(began.emit)
	$Edit/Colors.chosen.connect(func(color: Variant) -> void: adjusted.emit("color", color))
	$Edit/Colors.ended.connect(ended.emit)

func _add(id: String) -> void:
	var row := ROW.instantiate()
	row.name = id
	$List/Items.add_child(row)
	_rows[id] = row
	var base := Profiles.kind(id)
	row.setup(id)
	if base == "Score":
		row.tooltip_text = "hud.score_hint"
	elif base == "HitError":
		row.tooltip_text = "hud.hit_error_hint"
	elif base in HINTS:
		row.tooltip_text = HINTS[base]
	row.pressed.connect(picked.emit.bind(id))
	row.visibility_requested.connect(visibility_requested.emit.bind(id))
	row.remove_requested.connect(remove_requested.emit.bind(id))
	if base != id:
		var at: int = _rows[base].get_index() + 1
		while at < $List/Items.get_child_count() - 1 and Profiles.kind(str($List/Items.get_child(at).name)) == base:
			at += 1
		$List/Items.move_child(row, at)
		row.visible = _section(id) == _page

func _sync_rows(draft: Draft) -> void:
	for id: String in _rows.keys():
		if not Profiles.ITEMS.has(id) and not draft.current.has(id):
			var row: Control = _rows[id]
			$List/Items.remove_child(row)
			row.queue_free()
			_rows.erase(id)
	for id: String in draft.current:
		if id != Profiles.AREA and not _rows.has(id):
			_add(id)

func _reveal(id: String) -> void:
	if _selected == id and _rows.has(id) and _rows[id].is_visible_in_tree():
		$List.ensure_control_visible(_rows[id])

func _section(id: String) -> int:
	var base := Profiles.kind(id)
	if base in Profiles.TRAINING:
		return 3
	if base in Profiles.EXTRAS:
		return 2
	return 1 if base in Profiles.INFO else 0

func _insert(field: String) -> void:
	_tokens(false)
	$Appearance.insert(field)

func _tokens(open: bool) -> void:
	var changed: bool = $Tokens.visible != open
	$List.visible = not open
	$Tokens.visible = open
	if changed:
		(_tokens_in if open else _list_in).play()
	$Appearance.set_tokens(open)

func dismiss_tokens() -> bool:
	if not $Tokens.visible:
		return false
	_tokens(false)
	return true

func _tab(page: int) -> void:
	if _page != page:
		_list_in.play(0.36, 0.14)
	_tokens(false)
	_page = page
	for i in $Tabs.get_child_count():
		$Tabs.get_child(i).set_pressed_no_signal(page == i)
	$Tabs.select($Tabs.get_child(page), _motion)
	for id: String in _rows:
		_rows[id].visible = _section(id) == page
	$List.scroll_vertical = 0

func hint(id: String) -> String:
	return HINTS.get(Profiles.kind(id), "hud.hint")

func picking_color() -> bool:
	return $Edit/Colors.is_open() or $Appearance.popup_open() or $Edit/Metric.get_popup().visible

func _coordinate(value: float, axis: int) -> void:
	if not _syncing:
		coordinate.emit(axis, value)

func _start_drag() -> void:
	_dragging = true
	began.emit()

func _finish_drag() -> void:
	_dragging = false
	ended.emit()

func _slide(value: float, property: String) -> void:
	if _syncing:
		return
	if not _dragging:
		began.emit()
	adjusted.emit(property, roundi(value))
	if not _dragging:
		ended.emit()

func _option(enabled: bool, property: String) -> void:
	began.emit()
	adjusted.emit(property, enabled)
	ended.emit()

func set_motion(enabled: bool) -> void:
	_motion = enabled
	$Edit/ShowMs.motion_enabled = enabled

func sync(draft: Draft, bounds: Rect2, area: Vector2, artwork: bool, field_size: Vector2) -> void:
	_syncing = true
	var id := draft.selected
	var base := Profiles.kind(id)
	_sync_rows(draft)
	$List.offset_bottom = -378 - $Appearance.sync(draft)
	var total := 0
	for key: String in _rows:
		var shown := draft.shown(key)
		total += int(shown)
		_rows[key].sync(id == key, shown, draft.current.has(key))
	$Count.text = "%d  /  %d" % [total, _rows.size()]
	var stage := id == Profiles.AREA
	$PlayArea.set_pressed_no_signal(stage)
	$PlayArea/Size.text = "%d × %d" % [roundi(field_size.x), roundi(field_size.y)]
	if _selected != id:
		_tokens(false)
		_selected = id
		if not stage:
			if not _rows[id].visible:
				_tab(_section(id))
			_reveal.call_deferred(id)
	$Edit/Title.text = Profiles.caption(id)
	$Edit/Title.tooltip_text = Profiles.caption(id)
	$Edit/Scale.accessibility_name = "hud.zoom" if stage else "hud.scale"
	$Edit/Scale/Title.text = "hud.zoom" if stage else "hud.scale"
	$Edit/Opacity.visible = not stage
	$Edit/Width.visible = stage
	$Edit/Height.visible = stage
	var builtin: bool = draft.current.get(id, {}).get("builtin", false)
	var show_source := draft.shown(id) and (artwork or builtin)
	if $Edit/Source.visible != show_source:
		$Edit/Source.visible = show_source
		$Edit/Title.offset_right = 128 if show_source else 280
		$Edit/Title.add_theme_font_size_override("font_size", 18 if show_source else 20)
	$Edit/Source/Skin.set_pressed_no_signal(not builtin)
	$Edit/Source/Builtin.set_pressed_no_signal(builtin)
	$Edit/Reset.disabled = not draft.current.has(id)
	$Edit/Colors.visible = draft.shown(id) and base in Profiles.COLORABLE
	if $Edit/Colors.visible:
		$Edit/Colors.sync(draft.current.get(id, {}).get("color"))
	$Edit/ShowMs.visible = base == "HitError" and draft.shown(id)
	if $Edit/ShowMs.visible:
		$Edit/ShowMs.sync(draft.current.get(id, {}).get("show_ms", false))
	$Edit/Metric.visible = base == "Curve" and draft.shown(id)
	if $Edit/Metric.visible:
		$Edit/Metric.select(draft.current.get(id, {}).get("metric", 0))
	$Edit/Note.visible = not stage and not $Edit/Colors.visible and not $Edit/ShowMs.visible and not $Edit/Metric.visible
	$Edit/Note.text = NOTES.get(base, "") if draft.shown(id) else (
		"hud.hidden_score" if base == "Score" else "hud.hidden")
	if artwork and draft.shown(id) and bounds.size.length_squared() < 64:
		$Edit/Note.text = "hud.skin_hidden"
	var half := bounds.size / 2
	for axis in 2:
		var spin: SpinBox = _axes[axis]
		spin.min_value = floorf(half[axis])
		spin.max_value = ceilf(area[axis] - half[axis])
		spin.set_value_no_signal(roundf(bounds.get_center()[axis]))
		spin.editable = spin.min_value < spin.max_value
		spin.modulate.a = 1.0 if spin.editable else .55
		spin.tooltip_text = "hud.full_height" if stage and axis == 1 and not spin.editable else ""
	$Edit/Scale.min_value = Profiles.min_scale(id)
	$Edit/Scale.max_value = Profiles.max_scale(id)
	for property: String in _sliders:
		var slider: HSlider = _sliders[property]
		if slider.visible:
			slider.set_value_no_signal(draft.value(property))
			slider.get_node("Value").text = "%d%%" % draft.value(property)
	_syncing = false
