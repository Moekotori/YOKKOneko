extends Control
## A missing timing sample must not look like an exact zero.

func present(result: Dictionary) -> void:
	var hits: bool = result.hits > 0
	$Bars.histogram = result.histogram if hits else PackedInt32Array()
	$Bars.queue_redraw()
	$Early.visible = hits
	$Late.visible = hits
	$Precision.visible = hits
	$Bars.visible = hits
	$Median.visible = hits
	$Empty.visible = not hits
	if hits:
		$Early.display("studio.early", [result.early])
		$Late.display("studio.late", [result.late])
		$Median.display("studio.median", [result.median])
		$Precision.display("studio.precision", [result.mean, result.spread, result.hits])

func clear() -> void:
	$Bars.histogram = PackedInt32Array()
