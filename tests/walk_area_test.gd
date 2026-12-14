extends SceneTree
## Checks walk_area paths on a floor like the starter's, including its far side.
## Run: godot --headless --path <project> -s res://addons/gamekit/tests/walk_area_test.gd

const WalkArea := preload("res://addons/gamekit/staging/walk_area.gd")


func _init() -> void:
	var fails := []
	var a := WalkArea.new()
	a.limits = Rect2(-4.8, -4.8, 9.6, 9.6)
	a.obstacles.append(Rect2(1.0, -1.5, 1.0, 1.0))
	for goal in [Vector3(4, 0, -1), Vector3(-4.5, 0, -4.5), Vector3(4.5, 0, 4.5), Vector3(1.5, 0, -3)]:
		a.plan_to(Vector3(1.5, 0, 1), goal)
		if a.path.size() < 3 or a.path[a.path.size() - 1] != goal:
			fails.append("no path to %s: %s" % [goal, a.path])
		for p in a.path:
			if not a.clear(p):
				fails.append("path to %s crosses a block at %s" % [goal, p])
				break
	# A game may still set its own grid; a goal outside it gives no path instead of a straight line.
	a.region = Rect2i(-5, -5, 10, 10)
	a.plan_to(Vector3.ZERO, Vector3(4, 0, 4))
	if not a.path.is_empty():
		fails.append("goal outside a set region still gave a path: %s" % a.path)
	print("PASS walk_area" if fails.is_empty() else "FAIL walk_area\n" + "\n".join(PackedStringArray(fails)))
	quit(0 if fails.is_empty() else 1)
