extends SceneTree
## Checks the kit's story runner on its own example story, with no game loaded.
## Run: godot --headless --path <project> -s res://addons/gamekit/tests/story_runner_test.gd

const Runner := preload("res://addons/gamekit/story/story_runner.gd")
const StoryWalk := preload("res://addons/gamekit/testing/story_walk.gd")


func _init() -> void:
	var r := Runner.new()
	r.state_inputs = PackedStringArray(["hour", "mood", "items", "shown"])
	var ok := r.load_story("res://addons/gamekit/story/example_story.json")
	r.st = {"hour": 6, "mood": "calm", "items": ["map", "key"], "shown": [], "flags": {}, "transcript": []}
	var fails := []
	var door: Dictionary = r.nodes.door
	_eq(fails, "first visit", r.paras(door.text), ["Hello, traveller. It is hour 6.", "A keeper looks up."])
	var choices: Array = r.build_choices(door)
	_eq(fails, "choices", choices.map(func(c): return c.t), ["Say hello.", "Show the map.", "Show the key."])
	r.run_fx(choices[2].item.fx, choices[2].it)
	r.run_fx(choices[0].item.fx)
	_eq(fails, "after effects", r.paras(door.text), ["Back again, traveller. It is hour 7.", "The keeper nods."])
	_eq(fails, "lamp", r.paras(r.nodes.lamp.text), ["The lamp burns steady.", "You showed: key."])
	var report := StoryWalk.run(_runner, func(_seed): return {"hour": 6, "mood": "wild", "items": ["map"], "shown": [], "flags": {}, "transcript": []}, 200, Callable(), "door")
	_eq(fails, "walk unreached", report.unreached, [])
	_eq(fails, "walk endings", report.endings.keys(), ["home"])
	_eq(fails, "walk errors", report.errors + report.stuck, [])
	if not ok or not r.errors.is_empty():
		fails.append("runner errors: " + str(r.errors))
	print("PASS story_runner" if fails.is_empty() else "FAIL story_runner\n" + "\n".join(PackedStringArray(fails)))
	quit(0 if fails.is_empty() else 1)


func _eq(fails: Array, what: String, got, want) -> void:
	if got != want:
		fails.append("%s: got %s, want %s" % [what, got, want])


func _runner():
	var r := Runner.new()
	r.state_inputs = PackedStringArray(["hour", "mood", "items", "shown"])
	r.load_story("res://addons/gamekit/story/example_story.json")
	return r
