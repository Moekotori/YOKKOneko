extends HBoxContainer
## The tabs reflect the board currently visible, including a temporary search.
signal chosen(expanded: bool)

const TabMotion := preload("res://components/tab_motion.gd")
var motion := true
@onready var _marker := TabMotion.new(self, Vector2.ZERO)

func _ready() -> void:
	$Common.pressed.connect(chosen.emit.bind(false))
	$All.pressed.connect(chosen.emit.bind(true))
	_marker.moved.connect(queue_redraw.unbind(1))
	sort_children.connect(_align)

func present(expanded: bool) -> void:
	$Common.set_pressed_no_signal(not expanded)
	$All.set_pressed_no_signal(expanded)
	_align()

func _align() -> void:
	var button: Button = $All if $All.button_pressed else $Common
	var width := button.get_theme_font("font").get_string_size(button.tr(button.text),
		HORIZONTAL_ALIGNMENT_LEFT, -1, button.get_theme_font_size("font_size")).x
	var span := minf(button.size.x, width + 12.0)
	_marker.move_to(Vector2(button.get_rect().get_center().x - span * 0.5, span), motion)

func _draw() -> void:
	var line := _marker.bounds
	draw_rect(Rect2(line.x, size.y - 4, line.y, 4), $Common.get_theme_color("font_pressed_color"))
