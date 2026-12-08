namespace Nexoria.GodotApp.Visual
{
    /// <summary>
    /// Código dos shaders (linguagem de shader do Godot 4, spatial). Ficam em texto C# para o jogo não depender de arquivos
    /// importados. Visual alvo: anime semi-realista — sombra em 3 tons com tom frio, luz de borda, brilho especular de cabelo,
    /// contorno por casco invertido e chão com manchas de cor.
    /// </summary>
    public static class ShaderLib
    {
        const string Uniforms = @"
uniform vec4 albedo : source_color = vec4(1.0);
uniform vec4 shade_tint : source_color = vec4(0.62, 0.58, 0.82, 1.0);
uniform vec4 rim_color : source_color = vec4(1.0, 0.95, 0.86, 1.0);
uniform float rim_amount = 0.30;
uniform float rim_power = 3.0;
uniform float spec_amount = 0.0;
uniform float shade_floor = 0.50;
uniform float glow_amount = 0.0;
uniform float sway = 0.0;
";

        // Sombreamento em bandas: sombra (piso), meio-tom e luz. ATTENUATION já traz a sombra projetada.
        const string LightFn = @"
void light() {
	float lit = clamp(dot(NORMAL, LIGHT), 0.0, 1.0) * ATTENUATION;
	float floor_v = LIGHT_IS_DIRECTIONAL ? shade_floor : 0.0;
	float t = floor_v;
	t = mix(t, 0.78, smoothstep(0.015, 0.06, lit));
	t = mix(t, 1.0, smoothstep(0.50, 0.58, lit));
	vec3 tone = mix(shade_tint.rgb, vec3(1.0), smoothstep(floor_v, 1.0, t)) * t;
	DIFFUSE_LIGHT += tone * LIGHT_COLOR / PI;
	if (spec_amount > 0.0) {
		vec3 h = normalize(LIGHT + VIEW);
		float s = smoothstep(0.955, 0.972, dot(NORMAL, h)) * step(0.01, lit);
		SPECULAR_LIGHT += LIGHT_COLOR * s * spec_amount / PI;
	}
}
";

        /// <summary>Material principal (personagens, casas, árvores...). alpha=true só para o que é translúcido (fantasmas).</summary>
        public static string Toon(bool alpha, bool twoSided)
        {
            return "shader_type spatial;\nrender_mode " + (twoSided ? "cull_disabled" : "cull_back") + ";\n" + Uniforms + @"
void vertex() {
	if (sway > 0.0) {
		float h = max(VERTEX.y + 0.5, 0.0);
		vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
		VERTEX.x += sin(TIME * 1.7 + wp.x * 0.6 + wp.z * 0.45) * 0.07 * h * sway;
		VERTEX.z += cos(TIME * 1.3 + wp.x * 0.5 + wp.z * 0.7) * 0.05 * h * sway;
	}
}
void fragment() {
	float up = (INV_VIEW_MATRIX * vec4(normalize(NORMAL), 0.0)).y;
	ALBEDO = albedo.rgb * mix(0.72, 1.06, up * 0.5 + 0.5);
	ROUGHNESS = 1.0;
	float fres = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), rim_power);
	EMISSION = rim_color.rgb * fres * rim_amount + albedo.rgb * glow_amount;
" + (alpha ? "\tALPHA = albedo.a;\n" : "") + "}\n" + LightFn;
        }

        /// <summary>Contorno: o mesmo modelo, inflado ao longo da normal, mostrando só as faces de trás.</summary>
        public const string Outline = @"
shader_type spatial;
render_mode unshaded, cull_front, shadows_disabled;
uniform vec4 outline_color : source_color = vec4(0.09, 0.05, 0.12, 1.0);
uniform float thickness = 0.016;
void vertex() {
	float d = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
	VERTEX += NORMAL * thickness * clamp(d * 0.09, 0.8, 2.8);
}
void fragment() {
	ALBEDO = outline_color.rgb;
}
";

        /// <summary>Brilho sem iluminação (olhos que brilham, cristais, chamas). Valor acima de 1 alimenta o glow do ambiente.</summary>
        public const string Glow = @"
shader_type spatial;
render_mode unshaded, shadows_disabled;
uniform vec4 albedo : source_color = vec4(1.0);
uniform float intensity = 1.6;
void fragment() {
	ALBEDO = albedo.rgb * intensity;
}
";

        /// <summary>Camada por cima da malha (acerto, golpe telegrafado, atordoado): soma uma cor, sem mexer no material de base.</summary>
        public const string Overlay = @"
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back, shadows_disabled;
uniform vec4 tint : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float strength = 0.55;
void vertex() {
	VERTEX += NORMAL * 0.004;
}
void fragment() {
	ALBEDO = tint.rgb * strength;
	ALPHA = 1.0;
}
";

        /// <summary>Chão: duas cores em manchas largas, pontinhos de grama/flor e o mesmo sombreamento em bandas.</summary>
        public static string Ground()
        {
            return @"
shader_type spatial;
render_mode cull_back;
uniform vec4 base_color : source_color = vec4(0.55, 0.7, 0.35, 1.0);
uniform vec4 alt_color : source_color = vec4(0.45, 0.62, 0.3, 1.0);
uniform vec4 speck_color : source_color = vec4(0.85, 0.92, 0.6, 1.0);
uniform float patch_scale = 0.018;
uniform float speck_amount = 0.5;
uniform vec4 shade_tint : source_color = vec4(0.62, 0.58, 0.82, 1.0);
uniform float spec_amount = 0.0;
uniform float shade_floor = 0.55;
varying vec3 wpos;
float hash21(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}
float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}
void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
	float n = vnoise(wpos.xz * patch_scale) * 0.65 + vnoise(wpos.xz * patch_scale * 4.3) * 0.35;
	float band = floor(n * 4.0) / 4.0;
	vec3 col = mix(base_color.rgb, alt_color.rgb, smoothstep(0.30, 0.70, band + 0.12));
	vec2 cell = floor(wpos.xz * 1.7);
	float sp = step(1.0 - 0.07 * speck_amount, hash21(cell)) * step(0.35, hash21(cell + 7.0));
	col = mix(col, speck_color.rgb, sp * 0.55);
	ALBEDO = col;
	ROUGHNESS = 1.0;
}
" + LightFn;
        }
    }
}
