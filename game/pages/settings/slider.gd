extends HSlider
## A small reference mark shows the reset position once the handle moves away.
var baseline: float:
	set(percent):
		baseline = round(percent)
		queue_redraw()

func _draw() -> void:
	if value == baseline or max_value <= min_value:
		return
	var grip := get_theme_icon("grabber").get_width()
	var span := size.x - grip
	var at := inverse_lerp(min_value, max_value, baseline)
	if absf(at - ratio) * span < grip * 0.5 + 3:
		return
	var x := roundf(grip * 0.5 + at * span)
	if is_layout_rtl():
		x = size.x - x
	var center := Vector2(x, size.y * 0.5)
	var tick := Vector2(0, 6)
	draw_line(center - tick, center + tick, get_theme_color("reference"), 3)
