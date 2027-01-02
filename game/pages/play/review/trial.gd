extends VBoxContainer

const UI := preload("res://pages/song_select/palette.gd")
@onready var rules: OptionButton = %Rules
@onready var tails: CheckButton = %Tails
@onready var offset: SpinBox = %Offset
@onready var rail: HSlider = %Rail
var _options: Dictionary
var _result: Dictionary
var _pending := false

const Reveal := preload("res://components/motion/reveal.gd")
@onready var _plots_in := Reveal.new(%Plots)
@onready var _summary_in := Reveal.new(%Summary)

func present(source: Node, result: Dictionary) -> void:
	_result = result
	_options = $Review.Begin(source)
	if _options.is_empty():
		%Change.display("trial.error")
		return
	for label: String in _options.labels:
		rules.add_item(label)
	%Original.caption = "trial.original" if result.get("comparison", {}).is_empty() else "replays.recomputed"
	%Original.present(result)
	%TryHint.visible = result.get("suggestion") is int
	if %TryHint.visible:
		var shift: int = result.suggestion - result.song_ms
		%TryHint.display("trial.suggest", [shift])
		%TryHint.pressed.connect(func() -> void: offset.value = shift)
	$Review.Evaluated.connect(_present_trial)
	rules.item_selected.connect(func(_i: int) -> void: _request())
	tails.toggled.connect(func(_on: bool) -> void: _request())
	rail.value_changed.connect(func(v: float) -> void: offset.value = v)
	offset.value_changed.connect(func(v: float) -> void:
		if absf(v) > rail.max_value:
			_scale(absf(v))
		rail.set_value_no_signal(v)
		if v == 0:
			_scale(150)
		_request())
	reset()
	rules.grab_focus()

func _scale(limit: float) -> void:
	rail.min_value = -limit
	rail.max_value = limit

func reset() -> void:
	if _options.is_empty():
		return
	rules.select(_options.original)
	tails.set_pressed_no_signal(_options.tails)
	offset.set_value_no_signal(0)
	rail.set_value_no_signal(0)
	_scale(150)
	_request()

func finish() -> void:
	$Review.End()

func _request() -> void:
	tails.visible = _options.tail_options[rules.selected]
	if rules.selected == _options.original and (not tails.visible or tails.button_pressed == _options.tails) and offset.value == 0:
		$Review.CancelTrial()
		_present_trial(_result)
		return
	_pending = true
	%Change.display("trial.busy")
	%Change.modulate = UI.MUTED
	_summary_in.finish()
	_plots_in.finish()
	%Summary.modulate.a = 0.45
	%Plots.modulate.a = 0.45
	$Review.Recalculate(rules.selected, tails.button_pressed, roundi(offset.value))

func _present_trial(data: Dictionary) -> void:
	if data.is_empty():
		%Change.display("trial.error")
		return
	if _pending:
		_pending = false
		%Summary.modulate.a = 1.0
		%Plots.modulate.a = 1.0
		_summary_in.play(0.45, 0.15)
		_plots_in.play(0.45, 0.18)
	%Simulated.present(data)
	var delta: int = data.score - _result.score
	%Change.modulate = UI.MUTED if delta == 0 else (UI.PINK if delta < 0 else Color("77efcb"))
	%Empty.visible = data.hits == 0
	var median := "—" if %Empty.visible else "%+d ms" % roundi(data.median)
	%Change.display("trial.delta", [delta, data.accuracy - _result.accuracy, median],
		"trial.failed" if data.failure != "None" else "")
	var grades := PackedStringArray()
	for row: Dictionary in data.grades:
		grades.append("%s  %d" % [row.grade, row.count])
	if data.get("o2_score", -1) >= 0:
		grades.append("O2Jam  %d" % data.o2_score)
	if not data.get("score_details", []).is_empty():
		grades.append(tr("judge.score_details") % Array(data.score_details))
	%Grades.text = "      ".join(grades)
	%Histogram.histogram = data.histogram
	%Curve.curve = data.curve
	%Histogram.queue_redraw()
	%Curve.queue_redraw()
