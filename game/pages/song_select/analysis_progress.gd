extends HBoxContainer
## A dismissed batch stays quiet until the browser reports completion or resets.
const UI := preload("res://pages/song_select/palette.gd")
@onready var _arrival := preload("res://components/motion/reveal.gd").new(self)
@onready var _done: Label = %Done
var _dismissed := false

func _ready() -> void:
	$Close.pressed.connect(_dismiss)
	$Delay.timeout.connect(_reveal)
	$Wave.draw.connect(_draw_wave)

func present(done: int, total: int) -> void:
	if total <= 0:
		$Delay.stop()
		hide()
		_dismissed = false
		return
	if _dismissed:
		return
	if %Track.max_value != total:
		%Track.max_value = total
		%Total.text = "/ " + str(total)
		# Tabular numerals keep the title and close button fixed as the count grows.
		var font := _done.get_theme_font("font")
		var px := _done.get_theme_font_size("font_size")
		_done.custom_minimum_size.x = ceilf(font.get_string_size(str(total), HORIZONTAL_ALIGNMENT_LEFT, -1, px).x)
	_done.text = str(done)
	%Track.value = done
	if not visible and $Delay.is_stopped():
		$Delay.start()

func _reveal() -> void:
	show()
	_arrival.play(0.28, 0.16)

func _dismiss() -> void:
	_dismissed = true
	hide()

func _draw_wave() -> void:
	var center: Vector2 = $Wave.size * 0.5
	const HEIGHTS := [6, 15, 24, 12, 18, 7]
	for i in HEIGHTS.size():
		var point := center + Vector2((i - 2.5) * 4.5, 0)
		var half := Vector2(0, (HEIGHTS[i] - 3) * 0.5)
		$Wave.draw_line(point - half, point + half, UI.PINK, 3, true)
		$Wave.draw_circle(point - half, 1.5, UI.PINK, true, -1, true)
		$Wave.draw_circle(point + half, 1.5, UI.PINK, true, -1, true)
