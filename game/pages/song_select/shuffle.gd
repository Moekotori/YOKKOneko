extends RefCounted

# Chart identities survive a re-sort on return from play. Group rows have no chart identity.
var _history: Array[int] = []
var _visited := {}
var _scope := []

func clear() -> void:
	_history.clear()
	_visited.clear()

func listed(scope: Array) -> void:
	if _scope != scope:
		clear()
		_scope = scope

func previous(catalog: Node, browsing: bool) -> Vector2i:
	while not _history.is_empty():
		var identity: int = _history.pop_back()
		if browsing:
			return Vector2i(identity, 0)
		var target: Vector2i = catalog.LocateChart(identity)
		if target.x >= 0:
			return target
	return Vector2i(-1, -1)

func next(row: int, identity: int, count: int) -> Vector2i:
	if count < 2:
		return Vector2i(-1, -1)
	if _history.size() == 50:
		_history.pop_front()
	_history.push_back(identity)
	_visited[row] = true
	if _visited.size() >= count:
		_visited.clear()
		_visited[row] = true
	# Avoid weighting the first unvisited song after a long run of visited ones.
	if _visited.size() * 2 < count:
		var index := randi_range(0, count - 1)
		while _visited.has(index):
			index = randi_range(0, count - 1)
		return Vector2i(index, -1)
	var remaining := randi_range(0, count - _visited.size() - 1)
	for index in count:
		if not _visited.has(index):
			if remaining == 0:
				return Vector2i(index, -1)
			remaining -= 1
	return Vector2i(-1, -1)
