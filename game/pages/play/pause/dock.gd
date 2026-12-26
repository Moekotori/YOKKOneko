extends Control
## The strip reaches past display cutouts. Keep controls inside the safe area.

func _ready() -> void:
	$Offset.visibility_changed.connect(queue_redraw)

func _draw() -> void:
	var viewport := get_viewport_rect().size
	var left := -global_position.x
	var right := left + viewport.x
	var mid := size.x * 0.5
	var end := viewport.y - global_position.y
	draw_rect(Rect2(left, 0, viewport.x, end), Color("121225f5"))
	draw_colored_polygon(PackedVector2Array([Vector2(mid + 36, 0), Vector2(right, 0),
		Vector2(right, end), Vector2(mid + 36 - end * 0.38, end)]), Color("bdb3ff09"))
	draw_line(Vector2(left, 0), Vector2(right, 0), Color("eeeaff40"), 1.0, true)
	if $Offset.visible:
		return
	for x in [-5, 5]:
		draw_line(Vector2(mid + x + 18, 52), Vector2(mid + x - 18, 144), Color("9590b344"), 4, true)
