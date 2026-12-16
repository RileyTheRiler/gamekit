extends WorldEnvironment
## Add one instance per world. The key follows the sky's sun during transitions.

const PRESETS := {
	"golden_hour": {
		"zenith": Color("476d9e"), "horizon": Color("ffbd80"), "ground": Color("564036"),
		"key": Color("ffbb79"), "energy": 2.4, "pitch": -18.0, "ambient": 0.65,
		"fog": 0.004, "volume": 0.008, "blur": 1.3,
	},
	"overcast_rain": {
		"zenith": Color("667a90"), "horizon": Color("b0bec6"), "ground": Color("404851"),
		"key": Color("d0e1f7"), "energy": 0.65, "pitch": -53.0, "ambient": 0.85,
		"fog": 0.018, "volume": 0.018, "blur": 2.5,
	},
	"moonlit_night": {
		"zenith": Color("09132e"), "horizon": Color("3a507e"), "ground": Color("101526"),
		"key": Color("98bcff"), "energy": 0.34, "pitch": -32.0, "ambient": 0.42,
		"fog": 0.009, "volume": 0.006, "blur": 1.5,
	},
	"warm_interior": {
		"zenith": Color("715950"), "horizon": Color("d79b6a"), "ground": Color("493029"),
		"key": Color("ffd09a"), "energy": 1.2, "pitch": -62.0, "ambient": 0.8,
		"fog": 0.002, "volume": 0.003, "blur": 1.8,
	},
}

var key := DirectionalLight3D.new()
var _sky := ProceduralSkyMaterial.new()
var _transition: Tween


func _init(preset_name := "golden_hour", quality: Dictionary = {}) -> void:
	environment = Environment.new()
	environment.background_mode = Environment.BG_SKY
	environment.sky = Sky.new()
	environment.sky.sky_material = _sky
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	environment.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	environment.tonemap_mode = Environment.TONE_MAPPER_AGX
	environment.glow_enabled = quality.get("glow", true)
	environment.glow_intensity = 0.35
	environment.ssao_enabled = quality.get("ssao", true)
	environment.ssil_enabled = quality.get("ssil", true)
	environment.fog_enabled = quality.get("fog", true)
	environment.fog_sky_affect = 0.25
	environment.volumetric_fog_enabled = quality.get("volumetric_fog", false)
	key.shadow_enabled = quality.get("shadows", true)
	key.shadow_bias = 0.03
	key.shadow_normal_bias = 1.0
	key.rotation_degrees.y = -35.0
	add_child(key)
	blend_to(preset_name, 0.0)


func blend_to(preset_name: String, duration := 1.0) -> void:
	if not PRESETS.has(preset_name):
		push_error("Unknown lighting preset: " + preset_name)
		return
	if _transition and _transition.is_valid():
		_transition.kill()
	_transition = null
	if duration > 0.0 and is_inside_tree():
		_transition = create_tween().set_parallel().set_trans(Tween.TRANS_SINE)
		_transition.set_ease(Tween.EASE_IN_OUT)

	var p: Dictionary = PRESETS[preset_name]
	_apply(_sky, {
		"sky_top_color": p.zenith, "sky_horizon_color": p.horizon,
		"ground_horizon_color": p.horizon, "ground_bottom_color": p.ground,
	}, duration)
	_apply(environment, {
		"ambient_light_energy": p.ambient, "fog_light_color": p.horizon,
		"fog_density": p.fog, "volumetric_fog_density": p.volume,
	}, duration)
	_apply(key, {
		"light_color": p.key, "light_energy": p.energy,
		"rotation_degrees:x": p.pitch, "shadow_blur": p.blur,
	}, duration)


func _apply(target: Object, values: Dictionary, duration: float) -> void:
	for property in values:
		if _transition:
			_transition.tween_property(target, property, values[property], duration)
		else:
			target.set_indexed(property, values[property])
