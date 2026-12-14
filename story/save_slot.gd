extends RefCounted
## Two generations. Only replace the older copy after verifying a complete write.
var path: String
var revision := 0
var latest := -1
var recovered := false

func _init(slot_path: String):
	path = slot_path

func _read(file: String) -> Dictionary:
	if not FileAccess.file_exists(file):
		return {}
	var f := FileAccess.open(file,FileAccess.READ)
	if not f:
		return {}
	var header := f.get_line().split(" ")
	var body := f.get_buffer(f.get_length()-f.get_position()).get_string_from_utf8()
	if header.size()!=2 or not header[0].is_valid_int():
		return {}
	if (header[0]+"\n"+body).sha256_text()!=header[1]:
		return {}
	return {"revision":int(header[0]),"body":body}

func load_text() -> String:
	revision = 0
	latest = -1
	recovered = false
	var text := ""
	for i in 2:
		var file := path+str(i)
		var data := _read(file)
		if data.is_empty():
			recovered = recovered or FileAccess.file_exists(file)
		elif data.revision > revision:
			revision = data.revision
			latest = i
			text = data.body
	return text

func save_text(body: String) -> bool:
	if latest < 0:
		load_text()
	if body.is_empty():
		return false
	var target := 1 if latest == 0 else 0
	var file := path+str(target)
	var temp := file+".tmp"
	var f := FileAccess.open(temp,FileAccess.WRITE)
	if not f:
		return false
	var number := str(revision+1)
	f.store_line(number+" "+(number+"\n"+body).sha256_text())
	f.store_string(body)
	f.close()
	if _read(temp).get("body") != body:
		return false
	if DirAccess.rename_absolute(temp,file) != OK:
		return false
	revision += 1
	latest = target
	return true

