extends SceneTree
## Command-line model check. Exit code 0 only if every model passes.
##   godot --headless --path <project> -s res://addons/gamekit/testing/check_assets.gd -- \
##       res://assets/characters [more files or folders] [--profile=prop] [--clips=idle,walk,talk]
##       [--max-tris=20000] [--max-texture=2048] [--height=0.5:2.3] [--floor=0.08] [--log=res://assets/asset_log.csv]
##       [--provenance=error|warn|off] [--license=error|warn|off] [--json=user://asset_report.json]
## Folders are searched for .glb and .gltf files. See testing/README.md.

const AssetCheck := preload("res://addons/gamekit/testing/asset_check.gd")


func _init() -> void:
	var over := {}
	var paths: Array[String] = []
	var log_path := ""
	var json_path := ""
	for a in OS.get_cmdline_user_args():
		if not a.begins_with("--"):
			paths.append(a)
			continue
		var k := a.substr(2).get_slice("=", 0)
		var v := a.get_slice("=", 1)
		match k:
			"profile", "provenance", "license": over[k] = v
			"clips": over.clips = Array(v.split(",", false))
			"max-tris": over.max_tris = int(v)
			"max-texture": over.max_texture = int(v)
			"floor": over.floor = float(v)
			"height": over.height = [float(v.get_slice(":", 0)), float(v.get_slice(":", 1))]
			"log": log_path = v
			"json": json_path = v
			_:
				printerr("unknown option " + a)
				quit(2)
				return
	if paths.is_empty():
		printerr("usage: check_assets.gd -- FILE_OR_FOLDER ... [options]")
		quit(2)
		return
	var r := AssetCheck.rules(over)
	var rows := AssetCheck.read_log(log_path) if log_path != "" else {}
	var files: Array[String] = []
	for p in paths:
		if DirAccess.dir_exists_absolute(p):
			_find(p, files)
		else:
			files.append(p)
	var failed := 0
	var all := {}
	for f in files:
		var errors := []
		var root := AssetCheck.load_model(f, errors)
		var rep := AssetCheck.check(root, r, AssetCheck.provenance(f, rows), f) if root != null else {"ok": false, "errors": errors, "warnings": [], "stats": {}}
		if root != null:
			root.free()
		all[f] = rep
		if not rep.ok:
			failed += 1
		print("%s %s  %s" % ["PASS" if rep.ok else "FAIL", f, _stats(rep.stats)])
		for e in rep.errors:
			print("    error: " + e)
		for w in rep.warnings:
			print("    warn:  " + w)
	print("%d of %d models passed" % [files.size() - failed, files.size()])
	if json_path != "":
		var out := FileAccess.open(json_path, FileAccess.WRITE)
		if out != null:
			out.store_string(JSON.stringify({"rules": r, "models": all}, "\t"))
	quit(0 if failed == 0 and not files.is_empty() else 1)


func _find(dir: String, out: Array[String]) -> void:
	for f in DirAccess.get_files_at(dir):
		if f.get_extension().to_lower() in ["glb", "gltf"]:
			out.append(dir.path_join(f))
	for d in DirAccess.get_directories_at(dir):
		if not d.begins_with("."):
			_find(dir.path_join(d), out)


func _stats(s: Dictionary) -> String:
	var parts := []
	for k in ["tris", "height", "bones", "max_texture", "clips"]:
		if s.has(k):
			parts.append("%s=%s" % [k, ",".join(PackedStringArray(s[k])) if s[k] is Array else str(s[k])])
	return " ".join(PackedStringArray(parts))
