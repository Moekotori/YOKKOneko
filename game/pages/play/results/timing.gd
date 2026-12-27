extends Control
## Only successful head samples go into this histogram. No samples is distinct
## from a perfect 0 ms median, especially on early failures.

func present(result: Dictionary) -> void:
	var available: bool = result.get("hits", 0) > 0
	$Early.visible = available
	$Late.visible = available
	if available:
		$Early.text = tr("results.early") % result.early
		$Median.text = tr("results.median") % result.median
		$Late.text = tr("results.late") % result.late
	else:
		$Median.text = tr("trial.timing")
	$Plot.histogram = result.histogram if available else PackedInt32Array()
	$Plot.queue_redraw()
