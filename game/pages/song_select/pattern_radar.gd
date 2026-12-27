extends Control
## The plot and score rows use the same clockwise MinaCalc order and scale.

const UI := preload("res://pages/song_select/palette.gd")
const PatternNames := preload("res://components/difficulty/pattern_names.gd")
const RADIUS := 89.0
const LABELS := {
	"Stream": "STR", "Jumpstream": "JS", "Handstream": "HS",
	"Chordstream": "CS", "Bracketing": "BR", "Stamina": "STA",
	"JackSpeed": "JACK", "Chordjack": "CJ", "Technical": "TECH",
}
const GUTTER := 20.0
const ROW_START := 264.0
const ROW_STEP := 32.0
var _profile: Dictionary
var _shape: PackedVector2Array
var _labels: Array

func _ready() -> void:
	$Shape.draw.connect(_draw_shape)
	resized.connect(_centre_shape)
	resized.connect(_fit_footer)
	_centre_shape()
	_fit_footer()

func _fit_footer() -> void:
	$Footer/Dans.fit_width(size.x - 2 * GUTTER - $Footer.get_theme_constant("separation")
		- $Footer/Source.get_combined_minimum_size().x)

func _centre_shape() -> void:
	$Shape.position = Vector2(ROW_START * 0.5, $Footer.position.y * 0.5 + 4)
	queue_redraw()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		queue_redraw()

static func axis(index: int) -> Vector2:
	return Vector2.UP.rotated(TAU * index / 7.0)

static func normalized_shape(profile: Dictionary) -> PackedVector2Array:
	var top: float = profile.skills[profile.primary]
	var shape := PackedVector2Array()
	for skill: String in profile.skills:
		shape.append(axis(shape.size()) * (profile.skills[skill] / top))
	return shape

func present(profile: Dictionary, shape: PackedVector2Array, pending_keys := 0) -> void:
	_profile = profile
	_shape = shape
	if not profile.is_empty():
		_labels = profile.skills.keys()
	elif pending_keys in [4, 7]:
		_labels = PatternNames.axes(pending_keys)
	else:
		_labels = []
	$Footer/Dans.present(profile)
	queue_redraw()
	$Shape.queue_redraw()

func set_reveal(progress: float) -> void:
	modulate.a = smoothstep(0.16, 0.63, progress)
	$Shape.scale = Vector2.ONE * lerpf(0.65, 1.0, smoothstep(0.28, 1.0, progress))
	$Footer.modulate.a = smoothstep(0.72, 0.98, progress)

func _draw() -> void:
	var foot: float = $Footer.position.y
	for y in [0.5, foot + 0.5]:
		draw_line(Vector2(GUTTER, y), Vector2(size.x - GUTTER, y), Color(UI.MUTED, 0.19))
	_grid($Shape.position)
	var first := foot * 0.5 - 3.0 * ROW_STEP
	for i in 7:
		_row(i, first + i * ROW_STEP, "" if _labels.is_empty() else _labels[i])

func _grid(centre: Vector2) -> void:
	for level in range(1, 5):
		var rim := PackedVector2Array()
		for i in 7:
			rim.append(centre + axis(i) * RADIUS * level * 0.25)
		rim.append(rim[0])
		draw_polyline(rim, Color(UI.MUTED, 0.45 if level == 4 else 0.18), 1.0, true)
	for i in 7:
		draw_line(centre, centre + axis(i) * RADIUS, Color(UI.MUTED, 0.21), 1.0, true)

static func draw_profile(layer: CanvasItem, centre: Vector2, points: PackedVector2Array,
		radius: float, width: float, fill: Color) -> void:
	var shape := PackedVector2Array()
	for point in points:
		shape.append(centre + point * radius)
	shape.append(shape[0])
	# Separate sectors also handle charts with one or more empty axes.
	for i in 7:
		if shape[i] != centre and shape[i + 1] != centre:
			layer.draw_colored_polygon(PackedVector2Array([centre, shape[i], shape[i + 1]]), fill)
	layer.draw_polyline(shape, UI.PINK, width, true)

func _draw_shape() -> void:
	if _shape.is_empty():
		return
	var layer: Node2D = $Shape
	draw_profile(layer, Vector2.ZERO, _shape, RADIUS, 2.0, Color(UI.PINK, 0.20))
	var peak := _labels.find(_profile.primary)
	for i in 7:
		layer.draw_circle(_shape[i] * RADIUS, 5.0 if i == peak else 2.6,
			UI.PINK if i == peak else Color.WHITE, true, -1, true)

func _row(i: int, y: float, skill: String) -> void:
	var right := size.x - GUTTER
	var track := Rect2(ROW_START + 123.0, y - 2.0, right - 65.0 - ROW_START - 123.0, 4.0)
	draw_rect(track, Color(UI.MUTED, 0.14))
	var strong := get_theme_font("strong", "Song")
	var peak: bool = not _profile.is_empty() and skill == _profile.primary
	var label := tr(PatternNames.key(skill))
	var at: Vector2 = $Shape.position + axis(i) * (RADIUS + 19)
	if i == 1 or i == 6:
		at.y -= 6.0
	draw_string(strong, at + Vector2(-24, 5), LABELS.get(skill, skill), HORIZONTAL_ALIGNMENT_CENTER,
		48, 13, UI.PINK if peak else UI.MUTED)
	draw_string(strong if peak else get_theme_font("body", "Song"), Vector2(ROW_START, y + 6),
		label, HORIZONTAL_ALIGNMENT_LEFT, 118, 17, UI.PINK if peak else UI.LIGHT)
	if _profile.is_empty():
		draw_string(strong, Vector2(right - 60, y + 6), "—", HORIZONTAL_ALIGNMENT_RIGHT, 60, 18, UI.MUTED)
		return
	track.size.x *= _shape[i].length()
	draw_rect(track, UI.PINK if peak else UI.MUTED)
	draw_string(strong, Vector2(right - 60, y + 6), "%.2f" % _profile.skills[skill],
		HORIZONTAL_ALIGNMENT_RIGHT, 60, 18, UI.PINK if peak else Color.WHITE)
