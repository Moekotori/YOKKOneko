extends RefCounted
## Muted fixtures, including an ordinary song and a practice pack that must stay out.

static func make() -> String:
	var folder := OS.get_user_data_dir().path_join("dan-fixtures-v2")
	DirAccess.make_dir_recursive_absolute(folder)
	for cover in ["blue-signal.png", "waterfall-cute.png", "seaside.png"]:
		DirAccess.copy_absolute(ProjectSettings.globalize_path("res://assets/home/" + cover), folder.path_join(cover))
	var pcm := PackedByteArray()
	pcm.resize(160000 * 6)
	# Test the decoded signal before the muted output, not just the transport clock.
	for start in [2, 15]:
		for i in 8000:
			pcm.encode_s16((start * 8000 + i) * 2, roundi(512 * sin(TAU * 400 * i / 8000)))
	var audio := AudioStreamWAV.new()
	audio.format = AudioStreamWAV.FORMAT_16_BITS
	audio.mix_rate = 8000
	audio.data = pcm
	audio.save_to_wav(folder.path_join("probe.wav"))
	# Distinct densities make a stale or duplicated course badge observable.
	var intervals := {"INTRO-1st": 251, "INTRO-2nd": 201, "INTRO-3rd": 161, "1st": 125,
		"2nd": 101, "3rd": 81, "4th": 65, "5th": 51}
	for part in intervals:
		_write(folder, "4K Dan ~ REFORM ~", part, 4, "Rainfall, Moonlit Garden, Afterimage, Morning Star", false, intervals[part])
	_write(folder, "4K LN Dan Courses v2", "1st", 4)
	_write(folder, "Malody 4K Regular Dans v3", "Regular-3", 4)
	_write(folder, "Jinjin 7K Dan Course", "Regular-1", 7)
	_write(folder, "夜行段位", "七段", 7, "clear 93% songs=夜风|冬日|冰湖|曙光")
	_write(folder, "4K Dan ~ REFORM ~ Practice", "Jack Pack", 4)
	_write(folder, "Just a Song", "Marathon", 4)
	_write(folder, "5K 段位", "二段", 5)
	_write(folder, "Dan: Celestial -Intermediate I-", "Play #Short", 4, "", true)
	_write(folder, "Dan: Celestial -Intermediate I-", "Play #Extra", 4, "", true, 250)
	return folder

static func _write(folder: String, title: String, version: String, keys: int, tags := "", short := false, interval := 125) -> void:
	var path := folder.path_join((title + " " + version).validate_filename() + ".osu")
	var file := FileAccess.open(path, FileAccess.WRITE)
	var cover := ["blue-signal.png", "waterfall-cute.png", "seaside.png"][version.hash() % 3] as String
	file.store_string("""osu file format v14
[General]
Mode: 3
AudioFilename: probe.wav
[Metadata]
Artist: Various Artists
Title: %s
Creator: Fixture
Version: %s
Tags: %s
[Difficulty]
CircleSize: %d
OverallDifficulty: 8
HPDrainRate: 5
[Events]
0,0,"%s",0,0
2,11200,14700
2,28200,31700
2,40200,43700
[TimingPoints]
0,500,4,1,0,100,1,0
[HitObjects]
""" % [title, version, tags, keys, cover])
	var spans := [Vector2i(2000,11000),Vector2i(15000,28000),Vector2i(32000,40000),Vector2i(44000,56000)]
	if short:
		spans = [Vector2i(100,600)]
	for span: Vector2i in spans:
		for t in range(span.x, span.y + 1, interval):
			file.store_line("%d,192,%d,1,0,0:0:0:0:" % [32 + (t % 4) * 128, t])
	file.close()
