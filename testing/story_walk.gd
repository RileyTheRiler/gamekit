extends RefCounted
## Seeded random playthroughs of a story, for coverage and crash checks.
##
##   var report := StoryWalk.run(make_runner, make_state, 1000)
##   report.endings       {node id: count}
##   report.unreached     node ids no run entered
##   report.errors        runner errors, each with its seed
##   report.stuck         seeds that hit max_steps or a view the walker could not play
##
## make_runner: Callable returning a fresh runner (a story_runner.gd subclass).
## make_state:  Callable(seed) returning the starting state for that run.
## play:        optional Callable(runner, view, rng) -> view for views that are not "choices"
##              (dice checks and the like). Return {} if it cannot play the view.
## A run ends at a view with kind "ending" or with nothing to choose. A run whose runner returns
## an empty view (a missing node, a bad choice) is listed in stuck, and its error in errors.

const Rng := preload("res://addons/gamekit/story/mulberry32.gd")


static func run(make_runner: Callable, make_state: Callable, runs: int, play := Callable(), start_node := "", max_steps := 500) -> Dictionary:
	var endings := {}
	var seen := {}
	var errors := []
	var stuck := []
	var all_nodes := []
	for seed in runs:
		var r = make_runner.call()
		if all_nodes.is_empty():
			all_nodes = r.nodes.keys()
		var rng := Rng.new(seed + 1)
		r.st = make_state.call(seed)
		var v: Dictionary = r.enter(start_node if start_node != "" else all_nodes[0])
		var steps := 0
		while not v.is_empty():
			seen[v.id] = true
			if v.kind == "ending" or (v.kind == "choices" and v.choices.is_empty()) or v.kind == null:
				if v.kind == "ending":
					endings[v.id] = endings.get(v.id, 0) + 1
				break
			steps += 1
			if steps > max_steps:
				stuck.append(seed)
				break
			if v.kind == "choices":
				v = r.choose(r.st, int(rng.next() * v.choices.size()))
			elif play.is_valid():
				v = play.call(r, v, rng)
			else:
				stuck.append(seed)
				break
		if v.is_empty():
			stuck.append(seed)
		for e in r.errors:
			errors.append("seed %d: %s" % [seed, e])
	return {"endings": endings, "unreached": all_nodes.filter(func(k): return not seen.has(k)), "errors": errors, "stuck": stuck}
