extends SceneTree
## Checks testing/asset_check.gd on the fixtures in tests/fixtures (made by make_fixtures.gd):
## the good figure and crate pass; each broken figure fails for its one fault; budgets and
## provenance rules apply. Needs the project imported first (run_all.sh does that).
## Run: godot --headless --path <project> -s res://addons/gamekit/tests/asset_check_test.gd

const AssetCheck := preload("res://addons/gamekit/testing/asset_check.gd")
const DIR := "res://addons/gamekit/tests/fixtures/"
const CC0 := {"source": "test", "license": "CC0-1.0"}

var fails := []


func _init() -> void:
	# The good figure passes through Godot's importer and when read directly, with no warnings.
	for path in [DIR + "figure_ok.glb", ProjectSettings.globalize_path(DIR + "figure_ok.glb")]:
		var rep := _run(path, AssetCheck.rules(), CC0)
		_eq("figure_ok " + path.get_file(), [rep.errors, rep.warnings], [[], []])
		_eq("figure_ok stats", [rep.stats.get("tris"), rep.stats.get("bones"), "walk" in rep.stats.get("clips", [])], [156, 17, true])
	# Each broken figure fails for its own fault and nothing else.
	var faults := {
		"figure_bad_bone": "no head bone",
		"figure_no_walk": "no 'walk' clip",
		"figure_giant": "height 179.00 m",
		"figure_backwards": "faces -Z",
		"figure_floating": "not on the floor",
		"figure_no_material": "no material in the file",
	}
	for name in faults:
		var rep := _run(DIR + name + ".glb", AssetCheck.rules(), CC0)
		if rep.ok or rep.errors.size() != 1 or not faults[name] in rep.errors[0]:
			fails.append("%s: want one error with '%s', got %s" % [name, faults[name], rep.errors])
	# Props skip the rig checks; a prop is not a character.
	_eq("crate as prop", _run(DIR + "crate_ok.glb", AssetCheck.rules({"profile": "prop"}), CC0).errors, [])
	_eq("crate as character", _run(DIR + "crate_ok.glb", AssetCheck.rules(), CC0).errors, ["no skeleton"])
	# Budgets.
	_has("triangle budget", _run(DIR + "figure_ok.glb", AssetCheck.rules({"max_tris": 100}), CC0).errors, "156 triangles, over the 100 budget")
	_has("texture budget", _run(DIR + "figure_ok.glb", AssetCheck.rules({"max_texture": 8}), CC0).errors, "16x16, over the 8 px budget")
	_has("extra clip", _run(DIR + "figure_ok.glb", AssetCheck.rules({"clips": ["idle", "walk", "wave"]}), CC0).errors, "no 'wave' clip")
	# Provenance: from a sidecar, from a log, missing, or without a license.
	_eq("sidecar", AssetCheck.provenance(DIR + "figure_ok.glb").get("license"), "CC0-1.0")
	var log := "user://asset_check_test_log.csv"
	var f := FileAccess.open(log, FileAccess.WRITE)
	f.store_string("file,tool,model,credits,date,notes\ngame/assets/hero.glb,Blender,local rig,0,2026-12-13,\n")
	f.close()
	var row := AssetCheck.provenance("res://assets/hero.glb", AssetCheck.read_log(log))
	_eq("log row", row.get("tool"), "Blender")
	_has("no record", _run(DIR + "figure_ok.glb", AssetCheck.rules(), {}).errors, "no provenance record")
	var rep := _run(DIR + "figure_ok.glb", AssetCheck.rules(), row)
	_eq("log without license", [rep.ok, rep.warnings], [true, ["no license recorded"]])
	_eq("license required", _run(DIR + "figure_ok.glb", AssetCheck.rules({"license": "error"}), row).ok, false)
	_eq("provenance off", _run(DIR + "figure_ok.glb", AssetCheck.rules({"provenance": "off"}), {}).ok, true)
	# A file that is not there is reported, not crashed on.
	var errors := []
	_eq("missing file", [AssetCheck.load_model("/nonexistent/x.glb", errors), errors.size()], [null, 1])
	print("PASS asset_check" if fails.is_empty() else "FAIL asset_check\n" + "\n".join(PackedStringArray(fails)))
	quit(0 if fails.is_empty() else 1)


func _run(path: String, r: Dictionary, record: Dictionary) -> Dictionary:
	var errors := []
	var root := AssetCheck.load_model(path, errors)
	if root == null:
		return {"ok": false, "errors": errors, "warnings": [], "stats": {}}
	var rep := AssetCheck.check(root, r, record, path)
	root.free()
	return rep


func _has(what: String, list: Array, want: String) -> void:
	if not list.any(func(x): return want in x):
		fails.append("%s: no '%s' in %s" % [what, want, list])


func _eq(what: String, got, want) -> void:
	if got != want:
		fails.append("%s: got %s, want %s" % [what, got, want])
