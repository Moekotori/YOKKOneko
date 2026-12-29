extends SceneTree
## Windows smoke test. Use an isolated profile and a silent 320x180 MP4
## with a red upper half and blue lower half, at least two seconds long.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var movie_path := OS.get_environment("NEKO_STORY_MOVIE")
	if not OS.has_environment("NEKO_ISOLATED_ROUND") or not FileAccess.file_exists(movie_path):
		printerr("Isolate APPDATA and set NEKO_ISOLATED_ROUND and NEKO_STORY_MOVIE")
		quit(1)
		return
	var folder := OS.get_user_data_dir().path_join("fixture")
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var previous_alpha := root.transparent_bg
	DirAccess.make_dir_recursive_absolute(folder)
	DirAccess.copy_absolute(movie_path, folder.path_join("test.mp4"))
	var audio_data := PackedByteArray()
	audio_data.resize(48000)
	var sample := AudioStreamWAV.new()
	sample.format = AudioStreamWAV.FORMAT_16_BITS
	sample.mix_rate = 8000
	sample.data = audio_data
	sample.save_to_wav(folder.path_join("quiet.wav"))
	var pixel := Image.create(4, 4, false, Image.FORMAT_RGBA8)
	pixel.fill(Color.WHITE)
	pixel.save_png(folder.path_join("dot.png"))
	var stripes := Image.create(500, 417, false, Image.FORMAT_RGBA8)
	for y in stripes.get_height():
		stripes.fill_rect(Rect2i(0, y, 500, 1), Color8(0, (y % 8) * 32, 0))
	stripes.save_png(folder.path_join("stripes.png"))
	var path := folder.path_join("Test - Motion (Test) [4K].osu")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("""osu file format v14
[General]
Mode: 3
AudioFilename: quiet.wav
AudioLeadIn: 3200
WidescreenStoryboard: 1
[Metadata]
Artist: Test
Title: Motion
Creator: Test
Version: 4K
[Difficulty]
CircleSize: 4
[Events]
Video,-1100,"test.mp4",100,0
 S,0,-1100,,1
 F,0,-1100,0,0.5
 P,0,-1100,0,V
 P,0,-1100,0,A
Video,0,"test.mp4"
[TimingPoints]
0,500,4,1,0,100,1,0
[HitObjects]
64,192,2000,1,0,0:0:0:0:
""")
	file.close()
	file = FileAccess.open(folder.path_join("Test - Motion (Test).osb"), FileAccess.WRITE)
	file.store_string("""[Events]
Sprite,Overlay,Centre,"dot.png",320,240
 C,0,-1200,,0,255,0
 L,-1200,3
  L,0,2
   S,0,0,400,10
Sprite,Overlay,Centre,"dot.png",180,240
 S,0,-1200,1200,1.25
 C,0,-1200,,0,255,0
Sprite,Overlay,TopLeft,"stripes.png",150,200
 V,0,-1200,1200,0.004,0.04156675
""")
	file.close()

	var limit := Time.get_ticks_msec() + 7000
	var audio := load("res://app/WindowsAudio.cs").new() as Node
	root.add_child(audio)
	audio.SetGain(0.0)
	var page := load("res://pages/play/play.tscn").instantiate() as Control
	root.add_child(page)
	page.open(audio, {"mode": 0, "id": "", "hz": 48000, "frames": 0}, {}, path)
	var picker := page.get_node("Select")
	while (picker._chart.is_empty() or picker._busy()) and Time.get_ticks_msec() < limit:
		await process_frame
	if picker._chart.is_empty():
		quit(1)
		return
	var mods := page.get_node("Mods/Model")
	# Sample the composed background without the song selection exit tween.
	page._motion = false
	mods.ResetMods()
	mods.ToggleMod("cinema")
	page.visuals.set_gameplay(true, 100)
	page.visuals.set_video(true)
	page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	page._begin(picker._chart.index, picker._chart)
	var movie := page.get_node("Movie") as TextureRect
	var first := false
	var second := false
	while Time.get_ticks_msec() < limit and page._state not in ["error", "results"]:
		await process_frame
		if not movie.visible or not movie.texture:
			continue
		await RenderingServer.frame_post_draw
		var frame := root.get_texture().get_image()
		if page.get_node("Field/PlayArea/LaneBackdrop").visible:
			printerr("Cinema should not sample the lane background")
			break
		var size := frame.get_size()
		var upper := frame.get_pixel(size.x * 2 / 3, size.y * 2 / 5)
		var lower := frame.get_pixel(size.x * 2 / 3, size.y * 3 / 5)
		var dot := frame.get_pixel(size.x / 2, size.y / 2)
		var side := frame.get_pixel(size.x / 5, size.y * 2 / 5)
		print("Storyboard ", size, " offset ", movie.position, " top ", upper, " bottom ", lower, " overlay ", dot, " side ", side)
		if size != Vector2i(2560, 1440) or dot.g < .9 or dot.r > .1 or page.get_node("Storyboard").Drawn != 3:
			break
		# At 3 pixels per unit a 5-unit square is 15 rows high. At exact
		# half-pixels the reference includes the bottom row and excludes the top.
		if frame.get_pixel(860, 712).g > .1 or frame.get_pixel(860, 727).g < .9:
			printerr("Storyboard half-pixel coverage")
			break
		if abs(frame.get_pixel(771, 600).g8 - 48) > 3 or abs(frame.get_pixel(771, 601).g8 - 112) > 3:
			printerr("Storyboard odd-sized mip chain")
			break
		if not first:
			first = upper.b > .4 and upper.b < .6 and lower.r > .4 and lower.r < .6 and side.r < .1 and side.b < .1
			if not first:
				break
			while movie.position.x > 0 and Time.get_ticks_msec() < limit:
				await process_frame
		else:
			second = upper.r > .9 and lower.b > .9 and side.r > .9
			break
	if page._state == "playing":
		page.get_node("Round").Leave()
		while page._state != "select" and Time.get_ticks_msec() < limit:
			await process_frame
	var ok := first and second and not movie.visible and movie.texture == null and movie.position == Vector2.ZERO
	ok = ok and root.transparent_bg == previous_alpha
	print("Storyboard video transforms, cut, overlay and cleanup ", ok)
	if ok:
		mods.ResetMods()
		ok = await _check_background(page, picker, true, true, 65, limit)
	if ok:
		ok = await _check_background(page, picker, false, true, 35, limit)
	if ok:
		ok = await _check_background(page, picker, true, false, 35, limit)
	if ok:
		ok = await _check_background(page, picker, false, false, 35, limit)
	if ok:
		ok = await _check_background(page, picker, false, false, 100, limit)
	quit(0 if ok else 1)

func _check_background(page: Control, picker: Control, enabled: bool, video: bool, dim: int, limit: int) -> bool:
	while (picker._chart.is_empty() or picker._busy()) and Time.get_ticks_msec() < limit:
		await process_frame
	if Time.get_ticks_msec() >= limit:
		return false
	page.visuals.set_gameplay(enabled, dim)
	page.visuals.set_video(video)
	page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	page._begin(picker._chart.index, picker._chart)
	var movie := page.get_node("Movie") as TextureRect
	while Time.get_ticks_msec() < limit and page._state not in ["error", "results"]:
		await process_frame
		if page._state != "playing" or (video and not movie.visible):
			continue
		await RenderingServer.frame_post_draw
		var frame := root.get_texture().get_image()
		var board := page.get_node("Storyboard")
		var front := page.get_node("Field/StoryOverlay") as Control
		var ok := is_equal_approx(page.get_node("Shade").color.a, dim / 100.0)
		ok = ok and board.visible == (enabled or video) and front.visible == board.visible
		var backdrop := page.get_node("Field/PlayArea/LaneBackdrop") as ColorRect
		ok = ok and backdrop.visible == board.visible
		if not enabled and not video:
			# A late cover replaces the fallback without starting the storyboard.
			page._chart_cover(picker._chart.index, true, load("res://assets/home/waterfall-cute.png"))
			ok = ok and backdrop.visible == (dim < 100) and not board.is_processing()
			page._chart_cover(picker._chart.index, true, null)
			ok = ok and not backdrop.visible
		var brightness := 1.0 - dim / 100.0
		if enabled:
			# The overlay blends over a lane. Sample the same lane just above the dot.
			var green := lerpf(frame.get_pixel(860, 700).g, 1.0, brightness)
			ok = ok and absf(frame.get_pixel(860, 720).g - green) < 0.03
		else:
			ok = ok and board.Drawn == 0
		if video:
			ok = ok and absf(frame.get_pixel(1950, 576).b - 0.5 * brightness) < 0.03
			# The flipped clip changes from blue to red at y=720. The third
			# lane should soften that cut while the unobstructed side stays sharp.
			var top := frame.get_pixel(1410, 550)
			var bottom := frame.get_pixel(1410, 840)
			var contrast := bottom.r - top.r
			ok = ok and contrast > brightness * 0.12 and contrast < brightness * 0.32
			ok = ok and top.b - bottom.b > brightness * 0.12
			ok = ok and frame.get_pixel(1410, 710).r > top.r + 0.1 * contrast
			ok = ok and frame.get_pixel(1950, 710).r < 0.03
		else:
			ok = ok and not movie.visible and movie.texture == null
		if dim == 100:
			ok = ok and frame.get_pixel(420, 720).v < 0.01
		print("Gameplay storyboard ", enabled, " video ", video, " dim ", dim, "% ", ok)
		if ok and enabled and video:
			ok = await _check_dimming(page, limit)
		page.get_node("Round").Leave()
		while page._state != "select" and Time.get_ticks_msec() < limit:
			await process_frame
		return ok and page._state == "select"
	return false

func _check_dimming(page: Control, limit: int) -> bool:
	var model := page.get_node("Round")
	var board := page.get_node("Storyboard")
	var movie := page.get_node("Movie")
	var front := page.get_node("Field/StoryOverlay")
	for percent: int in [100, 65]:
		model.PauseRound()
		while page._state == "loading" and Time.get_ticks_msec() < limit:
			await process_frame
		if page._state != "paused":
			return false
		page.get_node("PauseMenu/%Dim/Slider").value = percent
		model.Restart(true, 0)
		while page._state == "loading" and Time.get_ticks_msec() < limit:
			await process_frame
		if page._state != "playing":
			return false
		var shown := percent < 100
		if page.get_node("Field/PlayArea/LaneBackdrop").visible != shown:
			return false
		if board.visible != shown or front.visible != shown or movie.visible != shown \
				or board.is_processing() != shown or board.Drawn != (3 if shown else 0):
			printerr("Unexpected storyboard layers after resuming at ", percent, "% dim")
			return false
	print("Fully dimmed storyboard and video hidden, restored on resume")
	return true
