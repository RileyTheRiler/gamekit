float surface_hash(vec3 p) {
	p = fract(p * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yxz + 33.33);
	return fract((p.x + p.y) * p.z);
}

float surface_noise(vec3 p) {
	vec3 cell = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	vec3 x = vec3(1.0, 0.0, 0.0);
	vec3 y = x.yxz;
	vec3 z = x.yzx;
	return mix(
		mix(mix(surface_hash(cell), surface_hash(cell + x), f.x),
			mix(surface_hash(cell + y), surface_hash(cell + x + y), f.x), f.y),
		mix(mix(surface_hash(cell + z), surface_hash(cell + z + x), f.x),
			mix(surface_hash(cell + z + y), surface_hash(cell + 1.0), f.x), f.y),
		f.z);
}
