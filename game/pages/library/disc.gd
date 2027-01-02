extends Control
## One material per visible disc. Colour follows the source's position in the local list.
const COLORS := ["42cefa", "f097bd", "9987ff", "56e6c1", "ffc378"]
var _surface: ShaderMaterial

func _ready() -> void:
	var surface := ShaderMaterial.new()
	surface.shader = preload("res://pages/library/disc.gdshader")
	var disc := ColorRect.new()
	disc.mouse_filter = MOUSE_FILTER_IGNORE
	disc.material = surface
	disc.show_behind_parent = true
	disc.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(disc)
	_surface = surface

func press(index: int) -> void:
	_surface.set_shader_parameter("ink", Color(COLORS[index % COLORS.size()]))
	_surface.set_shader_parameter("phase", index * 0.36)
