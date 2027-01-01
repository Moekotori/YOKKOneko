extends PanelContainer
signal configure
signal dismissed
const Motion := preload("res://components/motion/preference.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
@onready var _entry := preload("res://components/motion/reveal.gd").new(self)

func refresh(drawer: Control) -> void:
	visible = not drawer.visible and not drawer.osu_sync.file
	if visible:
		_entry.play(0.05, 0.22)

func _ready() -> void:
	%Configure.pressed.connect(func() -> void:
		hide()
		configure.emit()
		queue_free()
	)
	%Later.pressed.connect(func() -> void:
		PageTurn.popover(self, Motion.of(self).enabled)
		hide()
		dismissed.emit()
		queue_free()
	)
