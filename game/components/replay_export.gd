extends RefCounted

const Action := preload("res://bridge/ReplayAction.cs")
const Issue := preload("res://components/issue_text.gd")

static func recording(sheet: Control, catalog: Node, index: int, file: String, copy: Callable) -> void:
	var button: Button = sheet.action("take.mods", Callable())
	var job := Action.new()
	button.add_child(job)
	button.pressed.connect(func() -> void:
		button.disabled = true
		job.CopyMods(catalog, index, file)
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

static func add(sheet: Control, id: String, archived := false) -> void:
	var button: Button = sheet.action("take.export", Callable())
	var job := Action.new()
	button.add_child(job)
	button.pressed.connect(func() -> void:
		button.disabled = true
		job.Export(id, archived)
	)
	job.Finished.connect(func(path: String, error: String) -> void:
		if not sheet.visible:
			return
		button.disabled = false
		if error:
			sheet.status("%s", [Issue.new(error)])
		else:
			sheet.status("take.saved", [path])
	)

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
