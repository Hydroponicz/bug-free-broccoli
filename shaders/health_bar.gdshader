// Billboard health bar drawn on a single quad. One shared material; each zombie sets its own
// fill and opacity through per-instance uniforms, so hundreds of bars cost almost nothing.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

instance uniform float ratio = 1.0;
instance uniform float opacity = 1.0;
uniform vec4 fill_color : source_color = vec4(0.85, 0.12, 0.08, 1.0);
uniform vec4 back_color : source_color = vec4(0.06, 0.03, 0.03, 0.8);
uniform vec4 border_color : source_color = vec4(0.0, 0.0, 0.0, 1.0);

void vertex() {
	// Always face the camera, keep the quad's size.
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
	MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
}

void fragment() {
	vec4 col = UV.x < ratio ? fill_color : back_color;
	if (UV.x < ratio && UV.y < 0.45) {
		col.rgb *= 1.3; // a little shine on the top half
	}
	if (UV.y < 0.14 || UV.y > 0.86 || UV.x < 0.012 || UV.x > 0.988) {
		col = border_color;
	}
	ALBEDO = col.rgb;
	ALPHA = col.a * opacity;
}
