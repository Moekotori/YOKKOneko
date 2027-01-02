extends "res://pages/play/results/board/tile.gd"

var growth := 1.0:
	set(value):
		growth = value
		$Bars.scale.y = value

func _ready() -> void:
	$Bars.draw.connect(_draw_bars)
	resized.connect($Bars.queue_redraw)

func present(snapshot: Dictionary) -> void:
	super(snapshot)
	$Bars.queue_redraw()

func paint() -> void:
	heading("board.timing", 136)
	rule(55)
	if result.hits == 0:
		put(tr("studio.empty"), PAD, 150, size.x - 2 * PAD, 20, MUTED, HORIZONTAL_ALIGNMENT_CENTER)
		return
	put(tr("studio.median") % result.median, 158, 38, size.x - 158 - PAD, 17, MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	rule(113)
	rule(151)
	draw_dashed_line(Vector2(size.x / 2, 68), Vector2(size.x / 2, 189), MUTED, 1, 4)
	var w := size.x - PAD * 2
	rule(189)
	put("−100 ms", PAD, 212, 95, 16, MUTED)
	put("0", PAD, 212, w, 16, MUTED, HORIZONTAL_ALIGNMENT_CENTER)
	put("+100 ms", PAD, 212, w, 16, MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	put(tr("studio.early") % result.early, PAD, 248, w * 0.5, 18, ACCENT)
	put(tr("studio.late") % result.late, PAD + w * 0.5, 248, w * 0.5, 18, MUTED, HORIZONTAL_ALIGNMENT_RIGHT)

func _draw_bars() -> void:
	if not result.get("hits", 0):
		return
	var bars: PackedInt32Array = result.histogram
	var peak := 1
	for amount in bars:
		peak = maxi(peak, amount)
	var step := (size.x - PAD * 2) / maxi(1, bars.size())
	for i in bars.size():
		var height := 113.0 * bars[i] / peak
		var color := ACCENT if i < 20 else (MUTED if i > 20 else Color.WHITE)
		if height > 0:
			$Bars.draw_rect(Rect2(PAD + step * i, -height, step - 1.3, height), color)
