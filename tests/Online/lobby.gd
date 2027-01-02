extends SceneTree

var problems := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		problems += 1

func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.is_empty() or not args[0].begins_with("http://127.0.0.1:"):
		quit(2)
		return
	var page := preload("res://pages/play/play.tscn").instantiate()
	root.add_child(page)
	var catalog := page.get_node("Catalog")
	catalog.Scan("@builtin","")
	await catalog.Scanned
	catalog.Filter("",0,0,0,-1,-1,0,-1)
	var result: Array = await catalog.Listed
	_check(result[0] >= 1, "builtin chart")
	var chart: Dictionary = catalog.Level(0,0)
	var lobby := page.get_node("Online")
	var model := lobby.get_node("Model")
	var discord := preload("discord.gd").new()
	page.add_child(discord)
	lobby.bind_discord(discord)
	lobby.open(catalog,chart,page.get_node("Mods/Model"),page.get_node("Judgement/Model"),false)
	await process_frame
	lobby._endpoint.text = args[0]
	lobby._name.text = "Test_Scene"
	lobby._password.text = Crypto.new().generate_random_bytes(24).hex_encode()
	lobby._auth(true)
	var done: Array = await model.Completed
	_check(done[2] == "" and model.Account() == "Test_Scene", "register")
	_check(discord.check_offer(lobby, chart), "deferred Discord invite, server match and manual confirmation")
	lobby._events()
	var events := lobby.get_node("Events")
	var result_page: Array = await events.source.Done
	_check(result_page[2] == "" and result_page[1].events.size() > 0, "daily list")
	events._load(result_page[1].events[0].id)
	var daily: Array = await events.source.Done
	_check(daily[2] == "" and daily[1].songs.size() == 1, "daily chart")
	events._editor()
	events._add()
	events._name = "Sample"
	events._publish()
	var published: Array = await events.source.Done
	_check(published[2] == "" and published[1].events[0].host == model.Account(), "playlist")
	events._exit()
	events.source.StartEntry(model, catalog, published[1].events[0].id, chart.identity)
	var entry: Array = await events.source.Done
	_check(entry[2] == "" and entry[1].entry != "" and entry[1].song.index == chart.index, "entry matches local chart")
	var round_source := page.get_node("Round")
	lobby.prepare(round_source, {"event_round": true})
	_check(round_source.EventRound and discord.Contest == "discord.event", "fixed event rules")
	lobby.prepare(round_source, {})
	_check(not round_source.EventRound and discord.Contest.is_empty(), "ordinary rules restored")
	catalog.FilterScoreMods = true
	_check(catalog.FilterScoreMods and catalog.DisplayScores(chart.index,false,0,8).total == 0, "mod filter")
	catalog.FilterScoreMods = false
	var mods := page.get_node("Mods/Model")
	mods.ToggleMod("drill-jack")
	model.SelectGame(catalog, chart.index, mods, page.get_node("Judgement/Model"), "")
	_check(not model.HasChart() and not model.CanPost() and model.Restriction == "rules", "practice excluded")
	mods.ToggleMod("drill-jack")
	model.SelectGame(catalog, chart.index, mods, page.get_node("Judgement/Model"), "")
	_check(model.HasChart() and not model.Restriction, "ranking restored")
	lobby._watch()
	lobby._live._host()
	var live: Array = await lobby.get_node("Live").Updated
	_check(live[1] == "" and live[0].code.length() == 12, "invite")
	_check(discord.toggle(lobby, "discord.broadcast") and discord.Social.LiveShared, "share spectator route")
	lobby._live._stop()
	_check(not discord.Social.LiveShared, "stop spectator invite")
	lobby._live._back()
	lobby._board()
	done = await model.Completed
	_check(done[2] == "" and done[1].has("rows"), "board")
	lobby._main()
	lobby._command("create")
	done = await model.Completed
	_check(done[2] == "" and model.InRoom() and lobby._screen == "room", "create")
	_check(not discord.Social.RoomShared and discord.toggle(lobby, "discord.invite"), "opt-in Discord room")
	lobby._command("poll")
	lobby.view.close()
	await model.Completed
	_check(model.InRoom(), "browse during poll keeps unready membership")
	_check(not discord.Social.RoomShared, "closing room view withdraws invite")
	lobby.open(catalog,chart,page.get_node("Mods/Model"),page.get_node("Judgement/Model"),false)
	lobby._command("enqueue")
	await model.Completed
	_check(model.RoomState().queue.size() == 1, "enqueue from selection")
	lobby._command("ready")
	await model.Completed
	_check(model.RoomState().players[0].ready,"ready")
	lobby.view.close()
	await model.Completed
	_check(not model.InRoom(),"cancel on close")
	lobby.open(catalog,chart,page.get_node("Mods/Model"),page.get_node("Judgement/Model"),false)
	lobby._logout()
	await model.Completed
	_check(model.Account().is_empty(),"logout")
	page.queue_free()
	await process_frame
	print("Online scene checks: ",problems," errors")
	quit(int(problems != 0))
