extends BoxContainer

signal selected(id: String)
signal edit_requested(goal: Dictionary)
signal removed(id: String)

const UI := preload("res://pages/song_select/palette.gd")
const MINT := Color("73e4ce")
var _goal: Dictionary
var _confirm := false

func present(goal: Dictionary) -> void:
	_goal = goal
	var complete: bool = goal.achieved >= 0
	var accent := MINT if complete else UI.PINK
	$Chart/Priority.text = "P%d" % goal.priority
	$Chart/Priority.modulate = accent if complete or goal.priority == 1 else UI.MUTED
	$Chart/Info/Title.text = goal.title
	$Chart/Info/Title.tooltip_text = goal.title
	var rate := String.num(goal.rate, 6).pad_decimals(2) if absf(goal.rate - snappedf(goal.rate, .01)) < 1e-9 else String.num(goal.rate, 6)
	$Chart/Info/Level.text = "%dK   ·   %s×   ·   %s" % [goal.lanes, rate, goal.difficulty]
	$Chart/Info/Level.tooltip_text = $Chart/Info/Level.text
	var pb := "—" if goal.best < 0.0 else "%.2f%%" % goal.best
	$Progress/Numbers.text = "%s   →   %.2f%%" % [pb, goal.accuracy]
	$Progress/Bar.add_theme_stylebox_override("background", UI.panel(Color("35364d"), 3))
	$Progress/Bar.add_theme_stylebox_override("fill", UI.panel(accent, 3))
	$Progress/Bar.value = clampf(goal.best / goal.accuracy, 0.0, 1.0)
	$Progress/Distance.modulate = MINT if complete else UI.MUTED
	if complete:
		$Progress/Distance.text = tr("goals.date") % goal.date
	elif goal.best < 0.0:
		$Progress/Distance.text = tr("goals.unplayed")
	else:
		$Progress/Distance.text = tr("goals.gap") % (ceilf(goal.remaining * 100.0 - 1e-9) / 100.0)
	$Actions/Select.pressed.connect(func() -> void: selected.emit(goal.id))
	$Actions/Edit.pressed.connect(_edit)
	$Actions/Remove.pressed.connect(_remove)
	resized.connect(_fit)
	_fit()

func _fit() -> void:
	var stacked := size.x < 920.0
	if stacked == vertical and has_theme_constant_override("separation"):
		return
	vertical = stacked
	$Actions.custom_minimum_size.x = 0 if vertical else 330
	add_theme_constant_override("separation", 9 if vertical else 22)

func _edit() -> void:
	if not _confirm:
		edit_requested.emit(_goal)
		return
	_confirm = false
	$Actions/Edit.text = "goals.edit"
	$Actions/Remove.text = "common.remove"
	$Actions/Select.show()

func _remove() -> void:
	if _confirm:
		removed.emit(_goal.id)
		return
	_confirm = true
	$Actions/Select.hide()
	$Actions/Edit.text = "common.cancel"
	$Actions/Remove.text = "goals.confirm"
