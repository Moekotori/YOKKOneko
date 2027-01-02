extends "res://pages/play/results/board/tile.gd"
## Keep the median, histogram and sample statistics on the same scale for the whole round.

func present(snapshot: Dictionary) -> void:
	super(snapshot)
	$Empty.visible = result.hits == 0
	$Bars.visible = not $Empty.visible
	$Bars.histogram = result.histogram if $Bars.visible else PackedInt32Array()
	$Bars.queue_redraw()

func clear() -> void:
	result = {}
	stats = {}
	$Bars.histogram = PackedInt32Array()
	queue_redraw()

func paint() -> void:
	heading("board.timing", 245, "review.timing_hint")
	if result.hits == 0:
		return
	var width := size.x - 2.0 * PAD
	var samples := "%s  %d" % [tr("scatter.hits"), result.hits]
	put(samples, size.x - PAD - 230, 39, 230, 18, MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	put("MEDIAN", PAD, 85, 200, 17, MUTED, HORIZONTAL_ALIGNMENT_LEFT, &"strong")
	var median := "%+d" % result.median if result.median != 0 else "0"
	var number_width := get_theme_font("digits", "Song").get_string_size(median, HORIZONTAL_ALIGNMENT_LEFT, -1, 54).x
	put(median, PAD, 143, number_width + 5, 54, LIGHT, HORIZONTAL_ALIGNMENT_LEFT, &"digits")
	put("ms", PAD + number_width + 10, 142, 65, 25, MUTED)
	var stable: bool = result.hits >= 2
	put("UR", size.x * 0.5, 85, width * 0.5, 17, MUTED, HORIZONTAL_ALIGNMENT_RIGHT, &"strong")
	var ur := "%.1f" % stats.ur if stable and stats.has("ur") else "—"
	put(ur, size.x * 0.5, 143, width * 0.5, 54, LIGHT, HORIZONTAL_ALIGNMENT_RIGHT, &"digits")
	_balance(width)
	var gap := (size.y - 538) / 3.0
	var top := 489.0
	_pair("scatter.mean", "%+.1f ms" % result.mean, "scatter.spread",
		"%.1f ms" % result.spread if stable else "—", top, gap)
	_pair("±10 ms", _share("within_10"), "±20 ms", _share("within_20"), top + gap, gap)
	var y := top + gap * 2.5 + 8
	put(tr("review.range_90"), PAD, y, width - 154, 20, MUTED)
	var radius := "±%d ms" % stats.radius_90 if stats.has("radius_90") else "—"
	put(radius, size.x - PAD - 150, y, 150, 22, LIGHT, HORIZONTAL_ALIGNMENT_RIGHT, &"strong")
	rule(top + gap * 3)
	put(tr("review.samples"), PAD, size.y - 23, width, 17, MUTED)

func _balance(width: float) -> void:
	var counts: Array[int] = [result.early, result.hits - result.early - result.late, result.late]
	var labels := ["FAST", "0 ms", "LATE"]
	var colors := [ACCENT, LIGHT, Color("b1b4be")]
	var x := PAD
	for i in 3:
		var fraction: float = float(counts[i]) / result.hits
		var align: HorizontalAlignment = [HORIZONTAL_ALIGNMENT_LEFT, HORIZONTAL_ALIGNMENT_CENTER, HORIZONTAL_ALIGNMENT_RIGHT][i]
		var left := PAD + i * width / 3.0
		put("%s  %d" % [labels[i], counts[i]], left, 418, width / 3, 18, colors[i], align, &"strong")
		put("%.1f%%" % (100 * fraction), left, 455, width / 3, 29, colors[i], align, &"strong")
		var span := width * fraction
		if span > 0:
			draw_rect(Rect2(x, 473, maxf(1.0, span - 1.0), 5), colors[i])
		x += span

func _share(key: String) -> String:
	return "%.1f%%" % (100.0 * stats[key] / result.hits) if stats.has(key) else "—"

func _pair(left: String, first: String, right: String, second: String, top: float, height: float) -> void:
	var y := top + height * 0.5 + 8
	var column := (size.x - PAD * 2) * 0.5 - 21
	for i in 2:
		var x := PAD + i * (column + 42)
		put(tr(left if i == 0 else right), x, y, column - 124, 20, MUTED)
		put(first if i == 0 else second, x + column - 124, y, 124, 22, LIGHT, HORIZONTAL_ALIGNMENT_RIGHT, &"strong")
	rule(top + height)
