extends VBoxContainer

signal seek(seconds: float)
signal loop_requested(first_ms: int, last_ms: int)
signal practice(first: float, last: float, end_ms: int)
const UI := preload("res://pages/song_select/palette.gd")
var _sheet: Control
var _data: Dictionary
var _start := 0
var _stop := 0
var _active: Control
var _miss_index := 0

func open(sheet: Control, catalog: Node, chart: Dictionary, motion: bool) -> void:
	_sheet = sheet
	sheet.present("sections.title", "%s   ·   %s" % [chart.title, chart.version], Vector2(1540, 894), motion)
	sheet.items.add_child(self)
	sheet.dismissed.connect(_dismiss, CONNECT_ONE_SHOT)
	$Source.Loaded.connect(_present)
	for band in [$Hands, $Lanes]:
		band.pointed.connect(_point)
		band.activated.connect(_activate.bind(band))
	$Footer/Misses.pressed.connect(_next_miss)
	$Footer/Peak.pressed.connect(_peak)
	$Footer/Practice.pressed.connect(_practice)
	$Source.Read(catalog, chart.index)

func _dismiss() -> void:
	$Source.Cancel()
	queue_free()

func _present(data: Dictionary) -> void:
	if data.is_empty():
		$Wait.text = "sections.error"
		return
	_data = data
	$Wait.hide()
	if not data.axes.is_empty():
		$Hands.show()
		$Hands.present(data, true)
	else:
		$Lanes/Plot.custom_minimum_size.y = 342
		_sheet.fit_height(772)
		_sheet.status("sections.variable" if data.unscaled else "sections.physical")
	$Lanes.show()
	$Lanes.present(data, false)
	if data.has_replay:
		var total := 0
		for section: Vector3i in data.misses:
			total += section.z
		$Footer/Misses.text = tr("sections.history") % total
		$Footer/Misses.disabled = total == 0
		$Footer/Misses.show()
	if data.get("heat_error", false):
		_sheet.status("heat.error")
	elif not data.get("heat", []).is_empty():
		$Hands/Plot.custom_minimum_size.y -= 48
		$Lanes/Plot.custom_minimum_size.y -= 48
		if not $Hands.visible:
			_sheet.fit_height(826)
		$Heat.practice.connect(_heat_practice)
		$Heat.present(data)
	else:
		$HeatHint.show()
	$Footer.show()
	$Guide.show()
	$Guide.text = tr("sections.hint") % [data.step / data.rate / 1000.0, data.rate]
	_activate($Hands if $Hands.visible else $Lanes)
	var peak := maxi(0, _active.strongest())
	_point(peak, peak, false)
	_active.focus_plot()

func _activate(band: Control) -> void:
	_active = band
	$Footer/Peak.disabled = band.strongest() < 0

func _time(bin: int) -> int:
	return clampi(roundi(_data.origin + bin * _data.step), 0, _data.end)

func _point(bin: int, anchor: int, audition: bool) -> void:
	var a := mini(bin, anchor)
	var b := maxi(bin, anchor)
	if bin == anchor:
		var radius := maxi(1, roundi(3000.0 * _data.rate / _data.step))
		a = maxi(0, bin - radius)
		b = mini(_data.bins - 1, bin + radius)
	_show_range(bin, a, b)
	if audition:
		seek.emit(_time(bin) / 1000.0)

func _show_range(bin: int, a: int, b: int) -> void:
	_start = _time(a)
	_stop = _time(b + 1)
	$Lanes.mark(bin, a, b)
	if $Hands.visible:
		$Hands.mark(bin, a, b)
	$Footer/Cursor.text = UI.clock_ms(_time(bin))
	$Footer/Span.text = "%s   —   %s" % [UI.clock_ms(_start), UI.clock_ms(_stop)]
	$Footer/Practice.disabled = _stop <= _start

func _peak() -> void:
	var at: int = _active.strongest()
	if at >= 0:
		_point(at, at, true)
		_active.focus_plot()

func _next_miss() -> void:
	var section: Vector3i = _data.misses[_miss_index]
	_miss_index = (_miss_index + 1) % _data.misses.size()
	var at := clampi(floori((section.x - _data.origin) / _data.step), 0, _data.bins - 1)
	var pad := ceili(1500.0 * _data.rate / _data.step)
	var last := clampi(floori((section.y - _data.origin) / _data.step), at, _data.bins - 1)
	_show_range(at, maxi(0, at - pad), mini(_data.bins - 1, last + pad))
	seek.emit(_start / 1000.0)

func _heat_practice(bin: int) -> void:
	_point(bin, bin, false)
	if _stop > _start:
		_sheet.close()
		loop_requested.emit(_start, _stop)

func _practice() -> void:
	_sheet.close()
	practice.emit(_start / 1000.0, _stop / 1000.0, _data.end - 1)
