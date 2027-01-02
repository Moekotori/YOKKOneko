extends VBoxContainer
## Keep task lifetimes independent. An import, a star query and an I/O failure can coexist.
const Kind := preload("res://components/notifications/card.gd").Kind

func reset() -> void:
	for card in get_children():
		card.clear()

func begin(updating: bool) -> void:
	$Rating.clear()
	$Catalog.clear()
	if not updating:
		$Replay.clear()
		$Action.clear()
		$Scan.clear()
		$Scan.post("select.loading", [], Kind.PROGRESS)

func catalog(key: String, fields: Array) -> void:
	if key in ["library.scanning", "library.partial", "library.checking"]:
		$Scan.post(key, fields, Kind.PROGRESS)
		return
	$Scan.clear()
	if key.begins_with('["library.dropped"'):
		$Action.post(key, fields, Kind.INFO)
	elif key == "library.synced":
		$Catalog.post(key, fields, Kind.SUCCESS)
	elif key:
		$Catalog.post(key, fields, Kind.ERROR, 0.0)

func rating(done: int, total: int) -> void:
	if total > 0:
		$Rating.post("select.star_progress", [done, total], Kind.PROGRESS, 0.0, float(done) / total)
	else:
		$Rating.clear()

func save_problem(key: String) -> void:
	$Save.post(key, [], Kind.ERROR, 0.0)

func present(key: String, fields: Array = []) -> void:
	if key == "take.saved":
		$Action.post(key, fields, Kind.SUCCESS)
	elif key == "studio.save_error":
		$Save.post(key, fields, Kind.ERROR, 0.0)
	else:
		$Action.post(key, fields, Kind.WARNING if key == "library.unsupported" else Kind.INFO)

func notice(key: String, fields: Array) -> void:
	match key:
		"replays.scanning":
			$Replay.post(key, fields, Kind.PROGRESS)
		"replays.partial":
			$Replay.post(key, fields, Kind.WARNING, 6.0)
		"replays.result":
			$Replay.post("replays.imported", fields, Kind.WARNING if fields[2] else Kind.SUCCESS)
		_:
			$Replay.post(key, fields, Kind.SUCCESS)
