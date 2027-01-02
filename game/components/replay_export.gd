extends RefCounted

const Action := preload("res://bridge/ReplayAction.cs")
const Issue := preload("res://components/issue_text.gd")
const Tuning := preload("res://app/play_tuning.gd")
var _source: Node
var _index: int
var _tuning: Tuning

func _init(source: Node, index: int, tuning: Tuning) -> void:
	_source = source
	_index = index
	_tuning = tuning

func recording(sheet: Control, file: String, copy: Callable) -> void:
	var button: Button = sheet.action("take.mods", Callable())
	var job := Action.new()
	button.add_child(job)
	button.pressed.connect(func() -> void:
		button.disabled = true
		job.CopyMods(_source, _index, file)
	)
	job.Finished.connect(func(preset: String, error: String) -> void:
		if not sheet.visible:
			return
		button.disabled = false
		if error:
			sheet.status("%s", [Issue.new(error)])
		else:
			copy.call(preset)
	)
	add(sheet, file, true)

func add(sheet: Control, id: String, archived := false) -> void:
	var button: Button = sheet.action("take.export", Callable())
	# A bound method alone is weak. Keep the per-record context until the action is removed.
	var transfer := self
	button.pressed.connect(func() -> void: transfer.start(button, id, archived, sheet.status))

func start(button: Button, id: String, archived: bool, notify: Callable) -> void:
	if button.disabled:
		return
	button.disabled = true
	var job := Action.new()
	button.add_child(job)
	job.Finished.connect(func(path: String, error: String) -> void:
		job.queue_free()
		button.disabled = false
		if not button.is_visible_in_tree():
			return
		if error:
			notify.call("%s", [Issue.new(error)])
		else:
			notify.call("take.saved", [path.replace("\\", "/")])
	)
	job.Export(id, archived, _tuning.replay_format() if _tuning else "", _source, _index)

static func failure(sheet: Control, round_source: Node, done: Callable) -> void:
	var button: Button = sheet.action("take.failed", Callable(), true)
	var job := Action.new()
	button.add_child(job)
	button.pressed.connect(func() -> void:
		button.disabled = true
		job.Save(round_source)
	)
	job.Finished.connect(func(id: String, error: String) -> void:
		if not sheet.visible:
			return
		if error:
			sheet.status("%s", [Issue.new(error)])
			button.disabled = false
		else:
			done.call(id)
	)
