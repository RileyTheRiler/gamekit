shader_type spatial;
#include "noise.gdshaderinc"

uniform vec4 tint : source_color = vec4(0.56, 0.53, 0.49, 1.0);
uniform float roughness : hint_range(0, 1) = 0.78;
uniform float detail : hint_range(0, 1) = 0.28;
uniform vec3 grain_scale = vec3(3.0);
uniform float tiles_per_meter = 1.0;
uniform sampler2D albedo_tex : source_color, hint_default_white, repeat_enable;
uniform sampler2D normal_tex : hint_normal, repeat_enable;
uniform sampler2D orm_tex : hint_default_white, repeat_enable;
uniform bool use_albedo = false;
uniform bool use_normal = false;
uniform bool use_orm = false;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

vec3 project_map(sampler2D tex, vec3 p, vec3 w) {
	return texture(tex, p.zy).rgb * w.x
		+ texture(tex, p.xz).rgb * w.y
		+ texture(tex, p.xy).rgb * w.z;
}

void fragment() {
	vec3 n = normalize(mat3(INV_VIEW_MATRIX) * NORMAL);
	vec3 w = n * n;
	w *= w;
	w /= dot(w, vec3(1.0));
	vec3 p = world_pos * tiles_per_meter;
	float grain = surface_noise(world_pos * grain_scale) - 0.5;
	float grit = surface_noise(world_pos * 48.0) - 0.5;
	float relief = detail * (grain + 0.45 * grit);
	vec3 base = tint.rgb;
	if (use_albedo) {
		base *= project_map(albedo_tex, p, w);
	}
	ALBEDO = base * (1.0 + relief);
	vec3 orm = vec3(1.0, roughness, 0.0);
	if (use_orm) {
		orm = project_map(orm_tex, p, w);
	}
	AO = orm.r;
	ROUGHNESS = clamp(orm.g + relief * 0.35, 0.04, 1.0);
	METALLIC = orm.b;

	// Each projection contributes slopes along its two world UV axes.
	vec3 slope = vec3(grit, -grain, grain - grit) * detail * 0.32;
	if (use_normal) {
		slope.zy += (texture(normal_tex, p.zy).rg * 2.0 - 1.0) * w.x;
		slope.xz += (texture(normal_tex, p.xz).rg * 2.0 - 1.0) * w.y;
		slope.xy += (texture(normal_tex, p.xy).rg * 2.0 - 1.0) * w.z;
	}
	NORMAL = normalize(mat3(VIEW_MATRIX) * (n + slope - n * dot(n, slope)));
}
