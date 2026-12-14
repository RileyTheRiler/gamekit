extends SceneTree
## Checks the cast (per-character knowledge, feelings, memory, obligations, reactions), check_refs,
## saves and StoryWalk error reporting, on tests/cast_scene.json. No game loaded.
## Run: godot --headless --path <project> -s res://addons/gamekit/tests/cast_test.gd

const Runner := preload("res://addons/gamekit/story/story_runner.gd")
const StoryWalk := preload("res://addons/gamekit/testing/story_walk.gd")
const Rng := preload("res://addons/gamekit/story/mulberry32.gd")
const SCENE := "res://addons/gamekit/tests/cast_scene.json"

var fails := []


class Upgraded extends "res://addons/gamekit/story/story_runner.gd":
	func _migrate(state: Dictionary, from_version: int):
		if from_version == 1:
			state.flags["migrated"] = true
		return state


func _init() -> void:
	# The scene file is clean, and a broken one is caught without running it.
	var r := _runner()
	_eq("scene refs", r.check_refs(), [])
	var bad := _runner()
	bad.nodes.morning.choices[0].next = "nowhere"
	bad.nodes.noon.choices[0].fx.append(["do", "no_macro"])
	bad.nodes.noon.choices[1].fx.append(["cast", "learn", "baker", "x"])
	bad.nodes.noon.choices[2]["fx"] = [["cast", "shout", "guard"]]
	bad.nodes.afternoon.text.append("{{ m('no_such') }}")
	bad.nodes.afternoon.choices[0]["if"] = "feels(it,"
	var problems := bad.check_refs()
	for want in ["missing node 'nowhere'", "unknown effect macro 'no_macro'", "unknown cast member 'baker'", "unknown cast verb 'shout'", "unknown m 'no_such'", "does not parse"]:
		if not problems.any(func(p): return want in p):
			fails.append("check_refs missed: " + want + " in " + str(problems))

	# Every ending is reachable, and nothing errors or sticks.
	var report := StoryWalk.run(_runner, _state, 400, Callable(), "morning")
	_eq("walk unreached", report.unreached, [])
	_eq("walk endings", _sorted(report.endings.keys()), ["quarrel", "suspected", "ward_lit", "your_lamp"])
	_eq("walk errors", report.errors + report.stuck, [])

	# Same seed, same story; different seeds can differ.
	_eq("seed 7 twice", _walk(7).transcript, _walk(7).transcript)
	var outcomes := {}
	for s in 40:
		outcomes[_walk(s).ending] = true
	if outcomes.size() < 3:
		fails.append("40 seeds gave only " + str(outcomes.keys()))

	# Refusal: a stranger asking for the ward's oil is refused, and the cook remembers it.
	var st := _play([2, 2, 0, 0])
	_eq("refused", [st.cast.cook.state.answer, st.ending, st.cast.cook.feels.player], ["no", "ward_lit", -1])
	# Memory of help outweighs the cook's obligation to the ward.
	st = _play([0, 2, 0, 0])
	_eq("helped", [st.cast.cook.state.answer, st.ending, st.cast.cook.owes], ["yes", "your_lamp", ["ward_lamp"]])

	# Knowledge: the guard acts on the oil only once he believes it is there (he starts out wrong).
	st = _play([2, 2, 1, 0])
	_eq("guard unaware", [st.cast.guard.knows.oil_in_cellar, st.cast.guard.memory, st.ending], [false, [], "ward_lit"])
	# Relationship: told the same fact, he leaves the oil for a cook he likes...
	st = _play([2, 0, 1, 0])
	_eq("guard likes cook", [st.cast.guard.memory, st.ending], [["left_oil_for_cook"], "ward_lit"])
	# ...and takes it, without the player, from a cook he has been turned against.
	st = _play([2, 1, 1, 0])
	_eq("guard turned", [st.flags.oil, st.cast.guard.owes, st.ending], ["guard", [], "quarrel"])
	# Knowledge stays with the person told.
	_eq("isolation", [st.cast.guard.knows.has("cook_hoards"), st.cast.cook.knows.has("cook_hoards")], [true, false])

	# One event, two readings: the cook blames whoever her memory points to.
	_eq("cook blames guard", st.cast.cook.memory, ["guard_took_bread", "blames_guard"])
	st = _play([2, 1, 0, 0])
	_eq("cook blames player", [st.cast.cook.memory.has("blames_player"), st.cast.cook.memory.has("blames_guard"), st.ending], [true, false, "suspected"])
	# The guard reads the same event differently from the cook.
	r = _runner()
	r.st = _state(0)
	r.st.flags.oil = "nobody"
	r.run_fx([["cast", "notice", "oil_missing"]])
	_eq("two readings", [r.st.cast.guard.memory, r.st.cast.cook.memory], [["suspects_player"], ["guard_took_bread", "blames_guard"]])

	# Save after two choices, quit, load into a fresh runner: the rest plays out the same.
	var whole := _walk(11)
	var first := _runner()
	first.st = _state(11)
	var rng := Rng.new(12)
	var v: Dictionary = first.enter("morning")
	for i in 2:
		v = first.choose(first.st, int(rng.next() * v.choices.size()))
	var text := first.to_save({"rng": rng.a})
	var second := _runner()
	var extra = second.from_save(text)
	var rng2 := Rng.new(1)
	rng2.a = extra.rng
	v = second.st.view
	while v.kind != "ending":
		v = second.choose(second.st, int(rng2.next() * v.choices.size()))
	_eq("save and load", second.st.transcript, whole.transcript)
	_eq("save keeps ints", typeof(second.st.cast.guard.feels.cook), TYPE_INT)
	# Older saves migrate; newer saves and other stories are refused.
	var up := Upgraded.new()
	up.story_name = "cast"
	up.save_version = 2
	up.load_story(SCENE)
	up.from_save(text)
	_eq("migrate", up.st.flags.get("migrated"), true)
	var old := _runner()
	old.save_version = 0
	_eq("newer save refused", old.from_save(text), null)
	var other := _runner()
	other.story_name = "other"
	_eq("other story refused", other.from_save(text), null)
	_eq("junk refused", _runner().from_save("{not json"), null)
	_eq("file round trip", [first.save_file("user://cast_test.save", {"rng": rng.a}), _runner().load_file("user://cast_test.save")], [true, {"rng": rng.a}])

	# A broken reference shows up as a stuck seed with its error, not a crash.
	var broken := func():
		var b := _runner()
		b.nodes.noon.choices[2].next = "nowhere"
		return b
	report = StoryWalk.run(broken, _state, 30, Callable(), "morning")
	if report.stuck.is_empty() or not report.errors.any(func(e): return "missing node 'nowhere'" in e):
		fails.append("broken walk not reported: " + str(report.errors.slice(0, 2)))
	var oob := _runner()
	oob.st = _state(0)
	oob.enter("morning")
	_eq("bad choice index", [oob.choose(oob.st, 5), oob.errors.size()], [{}, 1])

	if not r.errors.is_empty():
		fails.append("runner errors: " + str(r.errors))
	print("PASS cast" if fails.is_empty() else "FAIL cast\n" + "\n".join(PackedStringArray(fails)))
	quit(0 if fails.is_empty() else 1)


func _runner() -> Runner:
	var r := Runner.new()
	r.story_name = "cast"
	r.load_story(SCENE)
	return r


func _state(_seed) -> Dictionary:
	var r := _runner()
	return {"flags": {"oil": "cellar"}, "transcript": [], "cast": r.new_cast()}


## Plays fixed choice indexes from the morning and returns the final state.
func _play(picks: Array) -> Dictionary:
	var r := _runner()
	r.st = _state(0)
	r.enter("morning")
	for i in picks:
		r.choose(r.st, i)
	if not r.errors.is_empty():
		fails.append("play %s: %s" % [picks, r.errors])
	return r.st


## Plays one seeded run the way StoryWalk does and returns {transcript, ending}.
func _walk(seed: int) -> Dictionary:
	var r := _runner()
	r.st = _state(seed)
	var rng := Rng.new(seed + 1)
	var v: Dictionary = r.enter("morning")
	while v.kind != "ending":
		v = r.choose(r.st, int(rng.next() * v.choices.size()))
	return {"transcript": r.st.transcript, "ending": r.st.ending}


func _sorted(a: Array) -> Array:
	a.sort()
	return a


func _eq(what: String, got, want) -> void:
	if got != want:
		fails.append("%s: got %s, want %s" % [what, got, want])
