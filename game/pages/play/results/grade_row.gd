extends Control
## The optional key-head limit is in chart milliseconds, just like F6.

const Ruler := preload("res://pages/play/judgement/ruler.gd")

func present(row: Dictionary, total: int, by_bpm: bool) -> void:
	var slot: int = row.get("slot", Ruler.COLORS.size())
	var color: Color = Ruler.COLORS[slot] if slot < Ruler.COLORS.size() else Ruler.MISS
	$Name.text = row.grade
	$Mark.color = color
	var window := _window(row, by_bpm)
	$Window.text = window + " ms" if row.has("early") and not by_bpm else window
	$Count.text = str(row.count)
	var ratio := float(row.count) / maxi(1, total)
	$Rail/Bar.value = ratio
	$Rail/Bar.modulate = color.lerp(Color("aaadb4"), 0.25)
	$Share.text = "%.2f%%" % (100 * ratio) if total > 0 else "—"

func _window(row: Dictionary, by_bpm: bool) -> String:
	if by_bpm and row.get("slot", 5) < Ruler.COLORS.size():
		return tr("results.by_bpm")
	if not row.has("early"):
		return "—"
	var early := String.num(row.early, 2).trim_suffix(".0")
	if row.late == 0:
		return "−" + early
	if is_equal_approx(row.early, row.late):
		return "±" + early
	return "−%s / +%s" % [early, String.num(row.late, 2).trim_suffix(".0")]
