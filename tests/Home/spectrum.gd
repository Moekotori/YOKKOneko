extends SceneTree
## Run with --headless --audio-driver Dummy. The song metadata stays fixed as the input changes.
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _probe() -> AudioStreamWAV:
	var sound := AudioStreamWAV.new()
	sound.format = AudioStreamWAV.FORMAT_16_BITS
	sound.mix_rate = 44100
	var pcm := PackedByteArray()
	pcm.resize(sound.mix_rate * 6)
	for i in sound.mix_rate * 2:
		var hz := 120 if i < sound.mix_rate else 8200
		pcm.encode_s16(i * 2, roundi(8192 * sin(TAU * hz * i / sound.mix_rate)))
	sound.data = pcm
	return sound

func _dominant(spectrum: TextureRect, high: bool) -> int:
	var deadline := Time.get_ticks_msec() + 800
	while Time.get_ticks_msec() < deadline:
		await process_frame
		if not spectrum.texture:
			continue
		var data: PackedByteArray = spectrum._image.get_data().slice(0, spectrum.texture.get_width())
		var level: int = Array(data).max()
		var band := data.find(level)
		if level > 120 and (band > 35 if high else band < 15):
			return band
	return -1

func _run() -> void:
	var buses := AudioServer.bus_count
	var scene := load("res://pages/home/home.tscn") as PackedScene
	var home := scene.instantiate()
	root.add_child(home)
	var player: Control = home.player
	var spectrum := home.get_node("Spectrum") as TextureRect
	spectrum.motion = true
	player.set_level(1.0, false)
	player.audio.stream = _probe()
	player.toggle()
	var low := await _dominant(spectrum, false)
	_check(low >= 0 and spectrum.texture != null and spectrum.texture.get_size() == Vector2(48, 2),
		"Original preview layout with live levels and peaks")
	player.set_level(1.0, true)
	_check(spectrum.texture == null and not spectrum.is_processing(), "Clear on mute")
	player.set_level(0.0, false)
	_check(spectrum.texture == null and not spectrum.is_processing(), "Clear at zero volume")
	player.set_level(1.0, false)
	player.seek(0.4)
	_check(spectrum.texture == null, "No old bands after seeking")
	var high := await _dominant(spectrum, true)
	_check(high >= 0, "Follow treble after seeking")
	player.toggle()
	_check(spectrum.texture != null and not spectrum.is_processing(), "Fade the last measured frame on pause")
	await create_timer(0.21).timeout
	_check(spectrum.texture == null and not spectrum.is_processing(), "Clear on pause")
	player.toggle()
	player.seek(0.72)
	await create_timer(0.32).timeout
	_check(player.audio.playing and spectrum.is_processing() and spectrum.texture == null, "No bars for silent PCM")
	player.stop_preview()
	# Let the Dummy mixer retire the last playback before tearing down the bus.
	await create_timer(0.22).timeout
	home.free()
	_check(AudioServer.bus_count == buses, "Release the preview bus")
	print("Home spectrum: bands %d/%d, %d errors" % [low, high, _errors])
	quit(int(_errors != 0))
