extends SceneTree

const Difficulty := preload("res://themes/difficulty_colors.gd")
const RangeControl := preload("res://pages/downloads/rating_range.gd")
const Style := preload("res://pages/downloads/style.gd")
var _errors := 0

func _expect(actual: Color, expected: Color, label: String) -> void:
	if not actual.is_equal_approx(expected):
		push_error("%s: expected %s, got %s" % [label, expected, actual])
		_errors += 1

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	_expect(Difficulty.fill(0), Color("aaaaaa"), "pending")
	_expect(Difficulty.fill(0.1), Color("4290fb"), "first rated colour")
	_expect(Difficulty.fill(2.25), Color("4fffd5").lerp(Color("7cff4f"), 0.5), "between stops")
	_expect(Difficulty.ink(6.49), Color(Color.BLACK, 0.75), "light badge")
	_expect(Difficulty.ink(6.50), Color("ffd966"), "dark badge")
	_expect(Difficulty.fill(9), Color.BLACK, "black badge")
	_expect(Difficulty.ink(9), Color("f6f05c"), "text gradient start")
	_expect(Difficulty.ink(10.6), Color("ff4e6f"), "text gradient middle")
	_expect(Difficulty.ink(19), Color("6563de"), "text gradient limit")
	_expect(Style.rating_color("OsuMania", 8.5, 4), Color("ffd966"), "high stars on dark surface")

	var slider := RangeControl.new()
	for spec: Array in [["OsuMania", 3.3, 3.3], ["Bms", 6, 3.3], ["Quaver", 16.5, 3.3], ["Etterna", 21, 4.2]]:
		slider.present(spec[0], -1, -1)
		_expect(slider.label_color(spec[1]), Difficulty.fill(spec[2]).lerp(Style.TEXT, 0.49), spec[0])
	slider.present("OsuMania", 2, 13)
	_expect(slider.label_color(4.9), Color("ff4e6f").lerp(Style.TEXT, 0.49), "extended scale")
	slider.free()
	_check_row()
	print("Difficulty colour checks: ", _errors, " errors")
	quit(int(_errors != 0))

func _check_row() -> void:
	var row := preload("res://pages/song_select/level_card.tscn").instantiate()
	root.add_child(row)
	var item := {"index": 1, "version": "Hard", "level": 4.87, "unit": "star", "keys": 4, "grade": ""}
	var surface: ShaderMaterial = row.get_node("Surface").material
	var meter: ShaderMaterial = row.get_node("Meter").material
	row.configure(item, 0, true, true)
	row.configure(item, 0, true, false)
	_expect(surface.get_shader_parameter("accent"), Difficulty.accent(4.87), "selected colour")
	_expect(meter.get_shader_parameter("tone"), Difficulty.accent(4.87), "meter accent")
	if not is_equal_approx(meter.get_shader_parameter("level"), 4.87) or meter.get_shader_parameter("fill") != 1.0 or surface.get_shader_parameter("selected") != 1.0:
		push_error("Fractional rating and settled highlight with motion disabled")
		_errors += 1
	row.configure(item.merged({"level": 0.0, "unit": "pending"}, true), 0, false, false)
	_expect(surface.get_shader_parameter("accent"), Difficulty.UNRATED, "recycled pending row")
	if surface.get_shader_parameter("selected") != 0.0 or row.get_node("Pointer").visible:
		push_error("Recycled row retained selection")
		_errors += 1
	row.free()
