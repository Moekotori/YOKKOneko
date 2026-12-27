extends PanelContainer
signal configure
signal dismissed

func refresh(drawer: Control) -> void:
	visible = not drawer.visible and not drawer.osu_sync.file

func _ready() -> void:
	%Configure.pressed.connect(func() -> void:
		hide()
		configure.emit()
		queue_free()
	)
	%Later.pressed.connect(func() -> void:
		hide()
		dismissed.emit()
		queue_free()
	)
