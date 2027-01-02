extends BaseButton

signal press_invalidated

const UI := preload("res://pages/song_select/palette.gd")
const POINTER_CENTER := Vector2(23, 34)
const SLIDE_TIME := 0.17
var level := -1
var _data: Dictionary
var _selected := false
var _motion := true
var _tone := Color.WHITE
var _move: Tween
var _pointer_move: Tween
var _destination := Vector2.INF
var _last := false
var _light: Tween
var _entry: Tween
var _highlight_change: Tween
@onready var _surface: ShaderMaterial = $Surface.material
@onready var _meter: ShaderMaterial = $Meter.material
var _over := 0.0:
	set(value):
		_over = value
		_surface.set_shader_parameter(&"hover", value)

func _ready() -> void:
	_surface.set_shader_parameter(&"rect_size", size)
	$Pointer.draw.connect(_draw_pointer)
	mouse_entered.connect(_highlight.bind(1.0))
	mouse_exited.connect(_highlight.bind(0.0))
	button_down.connect(queue_redraw)
	button_up.connect(queue_redraw)

func _highlight(value: float) -> void:
	if _light:
		_light.kill()
	if _motion:
		_light = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_light.tween_property(self, "_over", value, 0.16)
	else:
		_over = value

func configure(item: Dictionary, index: int, selected: bool, motion: bool, replacing := false) -> void:
	var fresh: bool = _data.get("index", -1) != item.index
	if fresh and button_pressed:
		press_invalidated.emit()
	if not fresh and _selected == selected and _motion == motion and _data == item:
		level = index
		return
	var selection_changed := _selected != selected
	_data = item
	level = index
	_motion = motion
	_selected = selected
	var color_level := UI.color_level(item)
	_tone = UI.Difficulty.accent(color_level)
	_surface.set_shader_parameter(&"accent", _tone)
	if fresh or not motion or selection_changed:
		if _highlight_change:
			_highlight_change.kill()
		if fresh or not motion:
			_surface.set_shader_parameter(&"selected", float(selected))
		else:
			_highlight_change = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
			_highlight_change.tween_property(_surface, "shader_parameter/selected", float(selected), 0.14)
	$Pointer.visible = selected
	$Pointer.modulate = _tone
	_meter.set_shader_parameter(&"tone", _tone)
	_meter.set_shader_parameter(&"level", color_level)
	$Name.text = item.version
	$SV.visible = item.get("has_sv", false)
	$Name.offset_right = 494.0 if $SV.visible else 550.0
	$Name.offset_left = 264.0 if item.get("scratch", false) else 212.0
	$Name.self_modulate = Color.WHITE if selected else UI.LIGHT
	$Pattern.present(item)
	$Pattern.position.x = $Name.offset_left
	$Pattern.modulate = UI.PINK if selected else UI.MUTED
	$Name.offset_bottom = 38.0 if $Pattern.visible else 62.0
	var font_size := 21 if item.version.length() > 18 else 23
	if $Name.get_theme_font_size(&"font_size") != font_size:
		$Name.add_theme_font_size_override(&"font_size", font_size)
	_update_tooltip()
	if fresh or not motion:
		if _light:
			_light.kill()
		_over = 1.0 if is_hovered() else 0.0
		if _entry:
			_entry.kill()
		if motion and not replacing:
			_meter.set_shader_parameter(&"fill", 0.0)
			_entry = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
			_entry.tween_property(_meter, "shader_parameter/fill", 1.0, 0.38)
		else:
			_meter.set_shader_parameter(&"fill", 1.0)
	queue_redraw()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and not _data.is_empty():
		_update_tooltip()

func _update_tooltip() -> void:
	tooltip_text = "%dK  /  %s\n%s" % [_data.keys, _data.version, tr("select.click_play")] if _data.version.length() > 18 else ""
	if _data.get("star_system", ""):
		tooltip_text += ("\n" if tooltip_text else "") + "%s  %s" % [_data.star_system, UI.rating_text(_data)]
		if _data.source_level > 0:
			tooltip_text += "    ·    %s  %.2f" % [_data.source_unit, _data.source_level]

func slide_out(target_y: float, travel: float) -> void:
	if _move:
		_move.kill()
	disabled = true
	mouse_filter = MOUSE_FILTER_IGNORE
	position.y = target_y + travel
	_move = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_move.tween_property(self, "position:y", target_y, SLIDE_TIME)
	_move.tween_callback(hide)

func retire(animate: bool, order: int) -> void:
	if not visible or (disabled and animate):
		return
	if _move:
		_move.kill()
	disabled = true
	mouse_filter = MOUSE_FILTER_IGNORE
	if not animate:
		hide()
		return
	_move = create_tween().set_parallel().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	_move.tween_property(self, "modulate:a", 0, 0.105).set_delay(order * 0.008)
	_move.tween_property(self, "position:x", position.x + 46, 0.135)
	_move.chain().tween_callback(hide)

func marker_center() -> Vector2:
	return get_transform() * ($Pointer.position + POINTER_CENTER)

func deselect() -> void:
	configure(_data, level, false, _motion)

func select_from(item: Dictionary, marker: Vector2) -> void:
	configure(item, level, true, _motion)
	_point_from(marker if _motion else Vector2.INF)

func _point_from(marker: Vector2) -> void:
	if _pointer_move:
		_pointer_move.kill()
	$Pointer.position = Vector2.ZERO
	if marker.is_finite():
		$Pointer.position = get_transform().affine_inverse() * marker - POINTER_CENTER
		_pointer_move = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_pointer_move.tween_property($Pointer, "position", Vector2.ZERO, SLIDE_TIME)

func place(target: Vector2, stagger: int, marker: Vector2, last: bool, travel := INF) -> void:
	if _last != last:
		_last = last
		_surface.set_shader_parameter(&"last", last)
	if _motion and stagger < 0 and is_inf(travel) and _destination == target:
		# A click during a slide must not restart this row's motion independently.
		if marker.is_finite():
			_point_from(marker)
		return
	_destination = target
	if _move:
		_move.kill()
	show()
	disabled = false
	mouse_filter = MOUSE_FILTER_STOP
	pivot_offset = POINTER_CENTER
	if not _motion or travel == 0.0:
		scale.y = 1.0
		position = target
		modulate.a = 1.0
		_point_from(marker if _motion else Vector2.INF)
		return
	var delay := 0.0
	if is_finite(travel):
		position = target + Vector2(0, travel)
		modulate.a = 1.0
		scale.y = 1.0
	if stagger >= 0:
		position = target + Vector2(46, -7)
		modulate.a = 0.0
		scale.y = 0.90
		delay = 0.019 * (stagger + 1)
	_point_from(marker)
	_move = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_move.tween_property(self, "position", target, 0.22 if stagger >= 0 else SLIDE_TIME).set_delay(delay)
	if modulate.a < 1.0:
		_move.tween_property(self, "modulate:a", 1.0, 0.14).set_delay(delay)
	if scale.y != 1.0:
		_move.tween_property(self, "scale:y", 1.0, 0.21).set_delay(delay)

func _draw_pointer() -> void:
	UI.icon($Pointer, "play", POINTER_CENTER, 18)

func _draw() -> void:
	if _data.is_empty():
		return
	if is_pressed():
		draw_line(Vector2(6, 20), Vector2(6, 48), _tone, 3, true)
	UI.badge(self, Rect2(41, 16, 100, 36), _data, _selected)
	var disc: bool = _data.get("scratch", false)
	var mode: String = _data.layout if disc else "%dK" % _data.keys
	draw_string(get_theme_font("body", "Song"), Vector2(151, 41), mode, HORIZONTAL_ALIGNMENT_CENTER, 45 if not disc else 98, 18 if disc else 20, UI.PINK if disc else UI.MUTED)
	UI.rank(self, _data.grade, Vector2(747, 34), 32)
