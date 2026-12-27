extends PanelContainer

signal submitted(id: String, rate: float, percent: float, priority: int)
signal cancelled
var _goal: Dictionary
var _original := 1.0

func _ready() -> void:
	%Save.pressed.connect(_save)
	%Cancel.pressed.connect(cancelled.emit)
	for field: SpinBox in [%Rate, %Accuracy, %Priority]:
		field.get_line_edit().select_all_on_focus = true

func edit(goal: Dictionary) -> void:
	_goal = goal
	visible = not goal.is_empty()
	if not visible:
		return
	%Title.text = "%s   ·   %s" % [goal.title, goal.difficulty]
	%Title.tooltip_text = %Title.text
	%Rate.step = 0.01 if absf(goal.rate - snappedf(goal.rate, 0.01)) < 1e-10 else 0.000001
	%Rate.value = goal.rate
	_original = %Rate.value
	%Accuracy.value = goal.accuracy
	%Priority.value = goal.priority
	%Cancel.visible = not goal.id.is_empty()
	%Save.text = "goals.add" if goal.id.is_empty() else "goals.save"

func _save() -> void:
	for field: SpinBox in [%Rate, %Accuracy, %Priority]:
		if field.get_line_edit().has_focus():
			field.apply()
	# Target BPM can produce an exact ratio between two display ticks.
	var rate: float = _goal.rate if absf(_original - %Rate.value) < 1e-9 else %Rate.value
	submitted.emit(_goal.id, rate, snappedf(%Accuracy.value, 0.01), roundi(%Priority.value))
