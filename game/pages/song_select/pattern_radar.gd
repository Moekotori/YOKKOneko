extends Control
## Seven fixed axes in MinaCalc order, scaled to the strongest skill.

const UI := preload("res://pages/song_select/palette.gd")
const RADIUS := 127.0
const FOOTER := 47.0
const ROSE := Color("ff91ba")
const LILAC := Color("c0afff")
const ICE := Color("80edff")
const LABELS := [Vector2(0, -175), Vector2(135, -94), Vector2(153, 24), Vector2(85, 138),
	Vector2(-85, 138), Vector2(-153, 24), Vector2(-135, -94)]
var _profile: Dictionary
var _shape: PackedVector2Array
var _peak: int
var _inks := PackedColorArray()
var _entry: Tween
var _amount := 1.0:
	set(value):
		_amount = value
		queue_redraw()

static func axis(index: int) -> Vector2:
	return Vector2.UP.rotated(TAU * index / 7.0)

static func normalized_shape(profile: Dictionary) -> PackedVector2Array:
	var top: float = profile.skills[profile.primary]
	var shape := PackedVector2Array()
	for skill: String in profile.skills:
		shape.append(axis(shape.size()) * (profile.skills[skill] / top))
	return shape

func reveal(profile: Dictionary, shape: PackedVector2Array, motion: bool) -> void:
	_profile = profile
	_shape = shape
	_peak = profile.skills.keys().find(profile.primary)
	# Keep the strongest axis pink even when a different skill takes the lead.
	_inks.clear()
	for i in 7:
		var distance := absi(i - _peak)
		_inks.append([ROSE, Color("efa5e7"), LILAC, ICE][mini(distance, 7 - distance)])
	_inks.append(_inks[0])
	$Note.text = "pattern.centre" if profile.keys == 7 else "pattern.heads"
	show()
	_amount = 1.0
	modulate.a = 1.0
	if motion:
		_entry = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_entry.tween_property(self, "modulate:a", 1.0, 0.17).from(0.0)
		_entry.tween_property(self, "_amount", 1.0, 0.30).from(0.18)

func dismiss() -> void:
	if _entry:
		_entry.kill()
		_entry = null
	hide()
	_profile = {}

func _draw() -> void:
	if _profile.is_empty():
		return
	var foot := size.y - FOOTER
	var mid := size.x * 0.5
	draw_line(Vector2(22, foot), Vector2(size.x - 22, foot), Color("ced9ff25"))
	UI.icon(self, "chart", Vector2(29, foot + FOOTER * 0.5), 18, LILAC)
	draw_set_transform(Vector2(mid, foot * 0.5 + 9))
	_sky()
	_grid()
	var labels: Array = _profile.skills.keys()
	var shape := PackedVector2Array()
	for i in 7:
		shape.append(_shape[i] * RADIUS * _amount)
		_label(i, labels[i], _profile.skills[labels[i]])
	_fill(shape)

func _sky() -> void:
	for pos in [Vector2(-210, -148), Vector2(173, -152), Vector2(-192, 100), Vector2(223, 119)]:
		UI.icon(self, "spark", pos, 12, Color("d2d5ff85"))
		UI.icon(self, "spark", pos + Vector2(10, -9), 5, Color("ffe5fcb5"))
	for pos in [Vector2(123, -178), Vector2(-94, -137), Vector2(-227, -19), Vector2(189, -13),
			Vector2(-234, 151), Vector2(-154, 84), Vector2(218, 87), Vector2(90, 98)]:
		draw_circle(pos, 1.5, Color("d0e7ff85"), true, -1, true)

func _grid() -> void:
	for level in range(1, 5):
		var rim := PackedVector2Array()
		for i in 7:
			rim.append(axis(i) * RADIUS * level * 0.25)
		rim.append(rim[0])
		draw_polyline(rim, Color("c5d3ff65") if level == 4 else Color("c5d3ff32"), 1.15, true)
	for i in 7:
		var point := axis(i) * RADIUS
		draw_line(Vector2.ZERO, point, Color("d9e1ff44"), 1.0, true)
		draw_circle(point, 2.2, Color("bbc4f8"), true, -1, true)
	# A fine dial outside the data grid leaves the outer heptagon as the scale limit.
	for i in 84:
		if i == _peak * 12:
			continue
		var dir := Vector2.UP.rotated(TAU * i / 84.0)
		var major := i % 12 == 0
		draw_line(dir * (RADIUS + 8), dir * (RADIUS + (13 if major else 11)),
			Color("dee1ff9c") if major else Color("d1d6ff4c"), 1.1 if major else 0.7, true)

func _fill(shape: PackedVector2Array) -> void:
	# Separate sectors also handle a chart with one or more empty axes.
	for i in 7:
		var j := (i + 1) % 7
		if shape[i].is_zero_approx() or shape[j].is_zero_approx():
			continue
		draw_polygon(PackedVector2Array([Vector2.ZERO, shape[i], shape[j]]),
			PackedColorArray([Color("9a88fa28"), Color(_inks[i], 0.56), Color(_inks[j], 0.56)]))
	var outline := shape.duplicate()
	outline.append(shape[0])
	draw_polyline(outline, Color("baaaff1a"), 12, true)
	draw_polyline(outline, Color("efeaff26"), 6, true)
	draw_polyline_colors(outline, _inks, 2.6, true)
	for i in 7:
		if i == _peak:
			continue
		draw_circle(shape[i], 9, Color(_inks[i], 0.16), true, -1, true)
		draw_circle(shape[i], 4.8, _inks[i], true, -1, true)
		draw_circle(shape[i], 2.6, Color.WHITE, true, -1, true)
	var peak := shape[_peak]
	draw_circle(peak, 15, Color(ROSE, 0.16), true, -1, true)
	draw_circle(peak, 8, ROSE, true, -1, true)
	UI.icon(self, "spark", peak, 23, Color.WHITE)

func _label(i: int, skill: String, value: float) -> void:
	var x: float = LABELS[i].x
	var align := HORIZONTAL_ALIGNMENT_CENTER if i == 0 else (HORIZONTAL_ALIGNMENT_LEFT if x > 0 else HORIZONTAL_ALIGNMENT_RIGHT)
	var pos: Vector2 = LABELS[i] - Vector2(66 if i == 0 else (132 if x < 0 else 0), 0)
	var ink := Color("ffd2e1") if i == _peak else UI.LIGHT
	draw_string(get_theme_font("strong", "Song"), pos, skill, align, 132, 18, ink)
	draw_string(get_theme_font("digits"), pos + Vector2(0, 25), "%.2f" % value, align, 132, 23, _inks[i])
