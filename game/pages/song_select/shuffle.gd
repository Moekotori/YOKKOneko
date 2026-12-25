extends RefCounted

var _history: Array[Vector2i] = []
var _visited := {}

func clear() -> void:
	_history.clear()
	_visited.clear()

func previous() -> Vector2i:
	return _history.pop_back() if not _history.is_empty() else Vector2i(-1, -1)

func next(current: Vector2i, count: int) -> Vector2i:
	if count < 2:
		return current
	if _history.size() == 50:
		_history.pop_front()
	_history.push_back(current)
	_visited[current.x] = true
	if _visited.size() == count:
		_visited.clear()
		_visited[current.x] = true
	var index := randi_range(0, count - 1)
	while _visited.has(index):
		index = posmod(index + 1, count)
	return Vector2i(index, 0)
