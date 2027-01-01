extends AudioStreamPlayer
## Standalone scenes use the Godot mixer. The native player never opens this bus.
const BANDS := 48
var _bus_name: StringName
var _analyzer: AudioEffectSpectrumAnalyzerInstance
var _edges := PackedFloat32Array()
var _levels := PackedByteArray()

func _open_analyzer() -> void:
	_bus_name = StringName("HomePreview_%d" % get_instance_id())
	var index := AudioServer.bus_count
	AudioServer.add_bus()
	AudioServer.set_bus_name(index, _bus_name)
	bus = _bus_name

	_levels.resize(BANDS)
	_edges.resize(BANDS + 1)
	var bin_hz := AudioServer.get_mix_rate() / 4096.0
	var upper := minf(12030.0, AudioServer.get_mix_rate() * 0.47)
	var bin := 0
	for i in BANDS + 1:
		var hz := 30.0 + 100.0 * (pow(1.0 + (upper - 30.0) / 100.0, float(i) / BANDS) - 1.0)
		bin = maxi(bin + 1, roundi(hz / bin_hz))
		_edges[i] = bin * bin_hz

func reset_spectrum() -> void:
	if _analyzer:
		AudioServer.remove_bus_effect(AudioServer.get_bus_index(_bus_name), 0)
		_analyzer = null

func read_spectrum() -> PackedByteArray:
	if not playing or stream_paused:
		return PackedByteArray()
	if _bus_name.is_empty():
		_open_analyzer()
	if not _analyzer:
		var index := AudioServer.get_bus_index(_bus_name)
		var effect := AudioEffectSpectrumAnalyzer.new()
		effect.fft_size = AudioEffectSpectrumAnalyzer.FFT_SIZE_2048
		effect.buffer_length = 0.2
		AudioServer.add_bus_effect(index, effect)
		_analyzer = AudioServer.get_bus_effect_instance(index, 0)
		return PackedByteArray()
	for i in BANDS:
		# Godot includes both endpoints. Keep each bin in exactly one band.
		var stereo := _analyzer.get_magnitude_for_frequency_range(_edges[i] + 0.01, _edges[i + 1] - 0.01)
		var db := linear_to_db(stereo.length() * 0.70710678)
		_levels[i] = roundi(clampf(1.0 + db / 72.0, 0.0, 1.0) * 255.0)
	return _levels

func _exit_tree() -> void:
	if _bus_name.is_empty():
		return
	var index := AudioServer.get_bus_index(_bus_name)
	bus = &"Master"
	_analyzer = null
	_bus_name = &""
	if index > 0:
		AudioServer.remove_bus(index)
