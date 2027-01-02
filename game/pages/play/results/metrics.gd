extends Control

const UI := preload("res://pages/song_select/palette.gd")
const MINT := Color("87c7d1")
const WARNING := Color("eda398")
var _best := false

func present(result: Dictionary, watching: bool, failed: bool) -> void:
	$Accuracy.text = "—" if result.get("judged", -1) == 0 or not result.has("accuracy") else "%.2f%%" % result.accuracy
	$ScoreLabel.text = "O2Jam" if result.get("o2_score", -1) >= 0 else "results.score"
	$Combo.text = "%d×" % result.combo if result.combo >= 0 else "—"
	$Breaks.text = str(result.get("miss", "—"))
	$Breaks.modulate = WARNING if result.get("miss", 0) else Color.WHITE
	var notice: Label = $Comparison
	_best = false
	queue_redraw()
	notice.modulate = Color("c9cbd2")
	if result.get("history", false):
		var parts := PackedStringArray()
		if result.get("game", ""):
			parts.append(result.game)
		elif result.best:
			parts.append(tr("select.personal_best"))
		if result.get("recomputed", false):
			parts.append(tr("replays.recomputed"))
		if result.played > 0:
			var local: int = result.played + Time.get_time_zone_from_system().bias * 60
			parts.append(Time.get_datetime_string_from_unix_time(local, true))
		notice.text = "   ·   ".join(parts)
	elif result.score_warning or result.warning:
		notice.modulate = WARNING
		var issues := PackedStringArray()
		if result.score_warning:
			issues.append(tr("studio.score_failed"))
		if result.warning:
			issues.append(tr("studio.trace_failed"))
		notice.text = "   ·   ".join(issues)
	elif result.get("momo", false):
		notice.text = ""
	elif watching or result.practice or result.get("watched", false) or failed:
		notice.text = tr("studio.unsigned")
	elif result.get("goal_reached", 0.0) > 0.0:
		_best = true
		notice.text = tr("goals.reached") % result.goal_reached
		notice.modulate = MINT
	elif result.get("previous", -1) < 0:
		notice.text = tr("results.first")
	else:
		var difference: int = result.score - result.previous
		if difference > 0:
			_best = true
			notice.text = "%s    +%d" % [tr("results.new_best"), difference]
			notice.modulate = MINT
		else:
			notice.text = "%s   %07d     %+d" % [tr("results.personal_best"), result.previous, difference]
	if result.get("o2_score", -1) >= 0 and result.score >= 0:
		notice.text = "YOKKO  %07d" % result.score + ("    ·    " + notice.text if notice.text else "")
	var width := notice.get_theme_font("font").get_string_size(notice.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 18).x
	var available := notice.size.x - (38.0 if _best else 0.0)
	notice.add_theme_font_size_override("font_size", clampi(floori(18 * available / maxf(width, 1.0)), 15, 18))

func _draw() -> void:
	if _best:
		var label: Label = $Comparison
		var width := label.get_theme_font("font").get_string_size(label.text,
				HORIZONTAL_ALIGNMENT_LEFT, -1, label.get_theme_font_size("font_size")).x
		UI.icon(self, "trophy", Vector2(size.x - minf(width, label.size.x) - 24, label.size.y * 0.5), 24, MINT)
