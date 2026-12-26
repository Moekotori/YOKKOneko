extends BaseButton
## The compact summary is the default, including on chart and rate changes.

const UI := preload("res://pages/song_select/palette.gd")
const Radar := preload("res://pages/song_select/pattern_radar.gd")
var motion := true
var _profile: Dictionary
var _shape := PackedVector2Array()

func _ready() -> void:
	toggled.connect(_toggle)
	mouse_entered.connect(queue_redraw)
	mouse_exited.connect(queue_redraw)
	$Summary.minimum_size_changed.connect(_fit)
	visibility_changed.connect(_fold_if_hidden)
	$Summary/Primary.add_theme_font_override("font", get_theme_font("grade", "Song"))
	$Panel.resized.connect(_panel_size)
	_panel_size()

func present(profile: Dictionary) -> void:
	button_pressed = false
	_profile = profile
	visible = not profile.is_empty()
	if not visible:
		return
	disabled = profile.skills.is_empty()
	mouse_filter = MOUSE_FILTER_IGNORE if disabled else MOUSE_FILTER_STOP
	tooltip_text = "" if disabled else "pattern.details"
	_shape = Radar.normalized_shape(profile) if not disabled else PackedVector2Array()
	$Summary/Primary.text = profile.primary
	$Summary/Secondary.visible = not profile.secondary.is_empty()
	$Summary/Separator.visible = $Summary/Secondary.visible
	$Summary/Secondary.text = profile.secondary
	$Summary/LN.visible = profile.ln > 0
	$Summary/Ratio.visible = profile.ln > 0
	$Summary/Ratio.text = "%.0f%%" % (profile.ln * 100)
	$Summary/Gap.visible = profile.ln > 0 and not disabled
	$Summary/MSD.visible = not disabled
	$Summary/Rating.visible = not disabled
	$Summary/Rating.text = "%.2f" % profile.msd
	$Summary/Estimate.visible = disabled
	queue_redraw()

func _fit() -> void:
	var row := $Summary
	size.x = maxf(custom_minimum_size.x, row.get_combined_minimum_size().x + row.offset_left - row.offset_right)

func _panel_size() -> void:
	$Panel.material.set_shader_parameter("rect_size", $Panel.size)
	$Panel.material.set_shader_parameter("header_height", size.y)

func _fold_if_hidden() -> void:
	if not is_visible_in_tree():
		button_pressed = false

func _toggle(expanded: bool) -> void:
	$Panel.offset_bottom = $Breakdown.size.y if expanded else 0.0
	if expanded:
		$Breakdown.reveal(_profile, _shape, motion)
	else:
		$Breakdown.dismiss()
	queue_redraw()

func _draw() -> void:
	if _profile.is_empty():
		return
	var lit := is_hovered() and not disabled
	$Panel.material.set_shader_parameter("hovered", lit)
	var centre := Vector2(25, size.y * 0.5)
	if disabled:
		UI.icon(self, "piano", centre, 24, UI.INK)
		return
	_draw_miniature(centre)
	var arrow := Vector2(size.x - 26, centre.y)
	var active := button_pressed or lit
	draw_circle(arrow, 14, UI.PINK if active else Color("f1ecff20"), true, -1, true)
	UI.icon(self, "up" if button_pressed else "down", arrow, 21, UI.INK if active else UI.LIGHT)

func _draw_miniature(centre: Vector2) -> void:
	var rim := PackedVector2Array()
	var outline := PackedVector2Array()
	for i in _shape.size():
		rim.append(centre + Radar.axis(i) * 14.5)
		outline.append(centre + _shape[i] * 10.5)
		var next := _shape[(i + 1) % _shape.size()]
		if not _shape[i].is_zero_approx() and not next.is_zero_approx():
			draw_colored_polygon(PackedVector2Array([centre, outline[i], centre + next * 10.5]), UI.INK)
	rim.append(rim[0])
	outline.append(outline[0])
	draw_polyline(rim, Color(UI.INK, 0.8), 1.2, true)
	draw_polyline(outline, UI.INK, 0.8, true)
	draw_circle(centre, 1.6, Color("ffe4ef"), true, -1, true)
