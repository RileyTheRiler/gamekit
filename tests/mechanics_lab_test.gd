extends SceneTree
## Discovered by run_all.sh. Set GAMEKIT_LAB_MODEL to an absolute local GLB path
## to additionally test an actual game rig; never copy game art into the kit.
const Lab := preload("res://addons/gamekit/testing/mechanics_lab.gd")
var failures: Array[String] = []

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	check_model(Lab.FIXTURE)
	var external := OS.get_environment("GAMEKIT_LAB_MODEL")
	if not external.is_empty():
		check_model(external)
	elif OS.get_environment("GAMEKIT_LAB_REQUIRE_MODEL") == "1":
		failures.append("GAMEKIT_LAB_MODEL is required for two-model acceptance")
	else:
		print("LAB external model not supplied; fixture only, Phase 2 not accepted")
	if failures.is_empty():
		print("PASS mechanics_lab")
	else:
		print("FAIL mechanics_lab\n" + "\n".join(failures))
	quit(0 if failures.is_empty() else 1)

func sample(path: String) -> Dictionary:
	var lab := Lab.new()
	lab.manual = true
	lab.model_path = path
	root.add_child(lab)
	for i in Lab.MAX_TICKS + 2:
		if lab.finished:
			break
		lab.step()
	var result := {"finished": lab.finished, "trace": lab.trace.duplicate(true),
		"phases": lab.phases.duplicate(), "restored": lab.restored,
		"issues": lab.failures.duplicate(), "heading": lab.max_heading_error,
		"camera_step": lab.max_camera_step}
	root.remove_child(lab)
	lab.free()
	return result

func check_model(path: String) -> void:
	var first := sample(path)
	var second := sample(path)
	print("LAB %s frames=%d max_heading_deg=%.3f max_camera_step_m=%.4f" %
		[path, first.trace.size(), first.heading, first.camera_step])
	for result in [first, second]:
		if not result.finished or not result.restored:
			failures.append(path + ": did not complete course and restore")
		if result.phases != ["walk", "save / restore", "sit", "stand", "kneel", "reach", "finish"]:
			failures.append(path + ": missing activity phase")
		for issue in result.issues:
			failures.append(path + ": " + issue)
	if first.trace.is_empty() or first.trace != second.trace:
		failures.append(path + ": fixed-step traces differ or are empty")
