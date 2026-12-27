extends BaseButton
## The button stores the user's choice even while analysis is unavailable.

signal expansion_changed(progress: float)

const UI := preload("res://pages/song_select/palette.gd")
const Radar := preload("res://pages/song_select/pattern_radar.gd")
const PatternNames := preload("res://components/difficulty/pattern_names.gd")
var motion := true:
	set(enabled):
		motion = enabled
		if not enabled and _slide:
			_toggle(button_pressed)
var _profile: Dictionary
var _shape := PackedVector2Array()
var _slide: Tween
var _progress := 0.0
var _hover := UI.panel(Color("ffffff10"), 10)

func _ready() -> void:
	toggled.connect(_toggle)
	mouse_entered.connect(queue_redraw)
	mouse_exited.connect(queue_redraw)
	$Summary.minimum_size_changed.connect(_fit)

func invalidate(keys: int) -> void:
	# Keep the open panel in place during the preview debounce. Never show
	# another chart's scores or briefly expose the preview underneath.
	if not button_pressed or disabled:
		present({})
		return
	_profile = {}
	_shape = PackedVector2Array()
	$Summary.hide()
	$Pending.show()
	$Breakdown/Radar.present(_profile, _shape, keys)
	queue_redraw()

func present(profile: Dictionary) -> void:
	_profile = profile
	$Pending.hide()
	$Summary.show()
	visible = not profile.is_empty()
	disabled = not visible or profile.skills.is_empty()
	_shape = PackedVector2Array() if disabled else Radar.normalized_shape(profile)
	if disabled:
		_hide_breakdown()
	elif button_pressed or $Breakdown.visible:
		$Breakdown/Radar.present(profile, _shape)
		if not $Breakdown.visible:
			$Breakdown.show()
			_advance(1.0)
	if not visible:
		return
	mouse_filter = MOUSE_FILTER_IGNORE if disabled else MOUSE_FILTER_STOP
	tooltip_text = "" if disabled else "pattern.details"
	var route: String = profile.get("mixed_route", "")
	if not route.is_empty():
		var value: Variant = profile.get("dan_numeric")
		tooltip_text = "Mixed · " + route + ("   %.2f" % value if value != null else "")
	$Summary/Primary.text = PatternNames.key(profile.primary)
	$Summary/Secondary.visible = not profile.secondary.is_empty()
	$Summary/Separator.visible = $Summary/Secondary.visible
	$Summary/Secondary.text = PatternNames.key(profile.secondary)
	$Summary/LN.visible = profile.ln > 0
	$Summary/Ratio.visible = profile.ln > 0
	$Summary/Ratio.text = "%.0f%%" % (profile.ln * 100)
	$Summary/Gap.visible = profile.ln > 0 and not disabled
	$Summary/MSD.visible = not disabled
	$Summary/Rating.visible = not disabled
	$Summary/Rating.text = "%.2f" % profile.msd
	if disabled:
		$Summary/Dans.present(profile)
	else:
		$Summary/Dans.hide()
	$Summary/Estimate.visible = disabled and not $Summary/Dans.visible
	$Arrow.visible = not disabled
	queue_redraw()

func _fit() -> void:
	var row := $Summary
	size.x = maxf(custom_minimum_size.x, row.get_combined_minimum_size().x + row.offset_left - row.offset_right)

func _hide_breakdown() -> void:
	if not $Breakdown.visible:
		return
	_stop_slide()
	$Breakdown.hide()
	_advance(0.0)

func _stop_slide() -> void:
	if _slide:
		_slide.kill()
		_slide = null

func _toggle(expanded: bool) -> void:
	_stop_slide()
	if expanded and not $Breakdown.visible:
		$Breakdown/Radar.present(_profile, _shape)
		$Breakdown.show()
		_advance(_progress)
	queue_redraw()
	var target := 1.0 if expanded else 0.0
	var duration := (0.33 if expanded else 0.23) * absf(target - _progress)
	if not motion or duration == 0.0:
		_advance(target)
		return
	# Reverse on the same timeline, including the clip, shape and chevron.
	_slide = create_tween()
	_slide.tween_method(_advance, _progress, target, duration)
	_slide.finished.connect(func() -> void: _slide = null)

func _advance(progress: float) -> void:
	_progress = progress
	var open := smoothstep(0.0, 0.88, progress)
	var height: float = $Breakdown/Radar.size.y * open
	$Panel.offset_bottom = height
	$Breakdown.offset_bottom = height
	$Arrow.rotation = PI * open
	$Breakdown/Radar.set_reveal(progress)
	if progress == 0.0 and not button_pressed:
		$Breakdown.hide()
		if _profile.is_empty():
			hide()
	expansion_changed.emit(progress)

func _draw() -> void:
	var lit := is_hovered() and not disabled
	if lit:
		draw_style_box(_hover, Rect2(Vector2.ZERO, size))
	var centre := Vector2(23, size.y * 0.5)
	if disabled:
		UI.icon(self, "piano", centre, 23, UI.MUTED)
		return
	_draw_miniature(centre)
	$Arrow.modulate = Color.WHITE if lit else UI.MUTED

func _draw_miniature(centre: Vector2) -> void:
	var rim := PackedVector2Array()
	for i in 7:
		rim.append(centre + Radar.axis(i) * 12.5)
	rim.append(rim[0])
	draw_polyline(rim, UI.MUTED, 1.3, true)
	if not _shape.is_empty():
		Radar.draw_profile(self, centre, _shape, 9.0, 1.0, UI.PINK)
