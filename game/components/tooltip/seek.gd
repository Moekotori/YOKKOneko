extends PanelContainer
## Scrubbing gives immediate feedback. Keep one readout on the rail, including during a drag.
@export var below := false

func present(fraction: float, stamp: String, stats := "", guide := "") -> void:
	var rail := get_parent_control()
	if not visible or stamp != $Body/Readout/Time.text or stats != $Body/Readout/Stats.text or guide != $Body/Guide.text:
		$Body/Readout/Time.text = stamp
		$Body/Readout/Stats.text = stats
		$Body/Readout/Stats.visible = not stats.is_empty()
		$Body/Guide.text = guide
		$Body/Guide.visible = not guide.is_empty()
		show()
		reset_size()
	var area := rail.get_global_transform_with_canvas().affine_inverse() * get_viewport_rect()
	var x := rail.size.x * fraction - size.x * 0.5
	var y := rail.size.y + 12 if below else -size.y - 12
	position = Vector2(x, y).clamp(area.position + Vector2(12, 12), area.end - size - Vector2(12, 12)).round()
