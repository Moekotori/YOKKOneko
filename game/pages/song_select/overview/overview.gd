extends VBoxContainer

signal seek(seconds: float)
signal practice(first: float, last: float)
const UI := preload("res://pages/song_select/palette.gd")
@onready var _strips: Control = $Body/Strips
@onready var _ln: VBoxContainer = $Body/LongNotes
var _sheet: Control
var _end := 0.0
@onready var _body_in := preload("res://components/motion/reveal.gd").new($Body)

func open(sheet: Control, catalog: Node, chart: Dictionary, motion: bool) -> void:
	_sheet = sheet
	sheet.present("overview.title", "%s   ·   %s" % [chart.title, chart.version], Vector2(1640, 900), motion)
	sheet.items.add_child(self)
	sheet.dismissed.connect(_dismissed, CONNECT_ONE_SHOT)
	_strips.seek.connect(seek.emit)
	_strips.practice.connect(_practice)
	_strips.cursor_changed.connect(_time)
	$Source.Loaded.connect(_present)
	resized.connect(_fit)
	$Source.Read(catalog, chart.index)

func _dismissed() -> void:
	$Source.Cancel()
	queue_free()

func _practice(first: float, last: float) -> void:
	_sheet.close()
	practice.emit(first, last)

func _present(data: Dictionary) -> void:
	if data.is_empty():
		$Wait.text = "overview.unavailable"
		return
	$Wait.hide()
	$Body.show()
	_body_in.play(0.26, 0.2)
	$Foot.show()
	_end = data.end / 1000.0
	_strips.present(data)
	_strips.grab_focus()
	_ln.visible = data.holds > 0
	if _ln.visible:
		_ln.get_node("Title").display("%s   ·   %d", [&"ln.title", data.holds])
		_ln.get_node("Radar").present(data)
		_mark(_ln.get_node("Busy"), "ln.peak", data.busy)
		_mark(_ln.get_node("Release"), "ln.releases", data.release)
		var switch_button: Button = _ln.get_node("Alternate")
		switch_button.visible = data.switches > 0
		if switch_button.visible:
			_mark(switch_button, "ln.alternate", data.alternate, data.switches)
	_fit()

func _fit() -> void:
	$Body.vertical = size.x < 900
	_ln.custom_minimum_size.x = 0 if $Body.vertical else 412

func _mark(button: Button, label: String, ms: int, switches := 0) -> void:
	var time := UI.clock_ms(ms)
	button.display(label, [time, switches] if switches else [time])
	button.pressed.connect(_strips.jump.bind(ms))

func _time(seconds: float) -> void:
	$Foot/Time.text = "%s   /   %s" % [UI.clock_ms(roundi(seconds * 1000)), UI.clock(_end)]
