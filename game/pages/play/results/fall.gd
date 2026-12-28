extends ColorRect
## The results screen owns the clock. Seeking to its end also releases the
## stopped field on a skip, retry, or interrupted transition.

signal coverage_changed(opacity: float)

var field: Control
var progress := 1.0:
	set(value):
		progress = value
		if not field:
			return
		if value >= 1.0:
			field.EndFall()
			field = null
			coverage_changed.emit(1.0)
			hide()
			return
		field.ShowFall(value)
		coverage_changed.emit(smoothstep(0.22, 1.0, value))
		material.set_shader_parameter(&"age", value)
		show()
