extends RefCounted
## Keep one library per game or level. Only unmodified presets are shared.

const SURFACE := preload("shaders/triplanar_surface.gdshader")
const WET := preload("shaders/wet_ground.gdshader")
const LEAVES := preload("shaders/foliage_sway.gdshader")

const SURFACES := {
	"stone": {"tint": Color("91877c"), "roughness": 0.81, "detail": 0.36},
	"wet_stone": {"tint": Color("827d77")},
	"wood": {
		"tint": Color("a16b41"), "roughness": 0.62, "detail": 0.52,
		"grain_scale": Vector3(25.0, 1.4, 25.0),
	},
	"plaster": {"tint": Color("ddd2bb"), "roughness": 0.9, "detail": 0.12},
	"foliage": {"tint": Color("61853e")},
}

var _cache: Dictionary[String, Material] = {}


func material(preset: String, maps: Dictionary = {}) -> Material:
	if not _cache.has(preset):
		if preset == "metal":
			var metal := StandardMaterial3D.new()
			metal.albedo_color = Color("a6a9ad")
			metal.metallic = 0.92
			metal.roughness = 0.32
			_cache[preset] = metal
		elif SURFACES.has(preset):
			var surface := ShaderMaterial.new()
			match preset:
				"wet_stone": surface.shader = WET
				"foliage": surface.shader = LEAVES
				_: surface.shader = SURFACE
			for param in SURFACES[preset]:
				surface.set_shader_parameter(param, SURFACES[preset][param])
			_cache[preset] = surface
		else:
			push_error("Unknown material preset: " + preset)
			return null

	if maps.is_empty():
		return _cache[preset]
	var custom: Material = _cache[preset].duplicate()
	if custom is StandardMaterial3D:
		_metal_maps(custom, maps)
	elif custom is ShaderMaterial:
		for slot in ["albedo", "normal", "orm"]:
			if preset == "foliage" and slot != "albedo":
				continue
			if maps.get(slot) is Texture2D:
				custom.set_shader_parameter(slot + "_tex", maps[slot])
				custom.set_shader_parameter("use_" + slot, true)
	return custom


func _metal_maps(metal: StandardMaterial3D, maps: Dictionary) -> void:
	if maps.get("albedo") is Texture2D:
		metal.albedo_texture = maps.albedo
	if maps.get("normal") is Texture2D:
		metal.normal_enabled = true
		metal.normal_texture = maps.normal
	if maps.get("orm") is Texture2D:
		metal.ao_enabled = true
		metal.ao_texture = maps.orm
		metal.ao_texture_channel = BaseMaterial3D.TEXTURE_CHANNEL_RED
		metal.roughness = 1.0
		metal.roughness_texture = maps.orm
		metal.roughness_texture_channel = BaseMaterial3D.TEXTURE_CHANNEL_GREEN
		metal.metallic = 1.0
		metal.metallic_texture = maps.orm
		metal.metallic_texture_channel = BaseMaterial3D.TEXTURE_CHANNEL_BLUE
