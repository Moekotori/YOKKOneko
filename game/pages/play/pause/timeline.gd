extends Control
## Read-only chart time. Practice keeps the full song, even across automatic loops.

const UI := preload("res://pages/song_select/palette.gd")
const CORAL := Color("ff9c9a")
var _density := PackedByteArray()
var _extent := 1.0
var _ratio := 0.0
var _section := Vector2(-1, -1)

func present(snapshot: Dictionary) -> void:
	var end := maxf(0, snapshot.end)
	var elapsed := clampf(snapshot.at, 0, end)
	_ratio = elapsed / maxf(1, end)
	$Times/Elapsed.text = UI.clock(elapsed / 1000.0)
	$Times/End.text = UI.clock(end / 1000.0)
	$Times/Percent.text = "%.1f%%" % (_ratio * 100.0)
	_density = snapshot.get("note_density", PackedByteArray())
	# A partial replay can stop before the end of the chart.
	_extent = maxf(1, snapshot.get("chart_end", end)) / maxf(1, end)
	var first: int = snapshot.get("from", -1)
	var last: int = snapshot.get("to", -1)
	_section = Vector2(-1, -1)
	$Times/Range.visible = first >= 0 and last > first
	if $Times/Range.visible:
		_section = (Vector2(first, last) / maxf(1, end)).clamp(Vector2.ZERO, Vector2.ONE)
		$Times/Range.display("    %s   %s – %s", [
			&"studio.practice", UI.clock(first / 1000.0), UI.clock(last / 1000.0)])
	queue_redraw()

func _draw() -> void:
	var base := 35.0
	var head := Vector2(size.x * _ratio, base)
	var region := size.x * _section
	if region.x >= 0:
		draw_rect(Rect2(region.x, 0, region.y - region.x, base), Color(CORAL, 0.13))
		for edge in [region.x, region.y]:
			draw_line(Vector2(edge, 0), Vector2(edge, base), CORAL, 2, true)
	var step := size.x * _extent / maxi(1, _density.size())
	for i in _density.size():
		var x := (i + 0.5) * step
		if x > size.x:
			break
		if _density[i] == 0:
			continue
		var tint := Color(CORAL, 0.73) if x < head.x else Color("edf0f661")
		if region.x >= 0 and (x < region.x or x > region.y):
			tint.a *= 0.33
		var height := 1.0 + 0.285 * _density[i]
		draw_rect(Rect2(x - minf(1.5, step * 0.30), base - height - 4, minf(3, step * 0.60), height), tint)
	draw_line(Vector2(0, base), Vector2(size.x, base), Color("e3e5ef66"), 2, true)
	if head.x > 0:
		draw_line(Vector2(0, base), head, CORAL, 2, true)
	draw_line(head, head - Vector2(0, 35), Color("fff9ee"), 2, true)
	draw_circle(head, 5, Color("fff9ee"), true, -1, true)
