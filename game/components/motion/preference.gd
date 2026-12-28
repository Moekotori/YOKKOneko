extends RefCounted
## The viewport carries the live preference. A preview or modal may further limit motion.
const KEY := &"_ui_motion"

class Setting extends RefCounted:
	signal stopped
	var _parent: Setting
	var _allowed := true
	var enabled: bool:
		get: return _allowed and (not _parent or _parent.enabled)

	func configure(parent: Setting, allowed: bool) -> void:
		var active := enabled
		if parent != _parent:
			if _parent:
				_parent.stopped.disconnect(_stop)
			_parent = parent
			if parent:
				parent.stopped.connect(_stop)
		_allowed = allowed
		if active and not enabled:
			_stop()

	func _stop() -> void:
		stopped.emit()

static func apply(root: Node, enabled: bool) -> void:
	if not root.has_meta(KEY):
		root.set_meta(KEY, Setting.new())
	var setting: Setting = root.get_meta(KEY)
	setting.configure(of(root.get_parent()) if root.get_parent() else null, enabled)

static func of(source: Node) -> Setting:
	var node := source
	while node.get_parent() and not node.has_meta(KEY):
		node = node.get_parent()
	if not node.has_meta(KEY):
		apply(node, true)
	return node.get_meta(KEY)
