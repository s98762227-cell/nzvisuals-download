class_name Bodycam
extends CanvasLayer
## Bodycam-style post effect (lens distortion, chromatic aberration, grain, vignette,
## REC indicator and timestamp). Every part can be disabled in Settings.

const SHADER := """
shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear, repeat_disable;
uniform float lens = 0.18;
uniform float aberration = 0.0025;
uniform float grain = 0.05;
uniform float vignette = 0.55;
uniform float desat = 0.15;
float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
void fragment() {
	vec2 uv = SCREEN_UV * 2.0 - 1.0;
	float r2 = dot(uv, uv);
	vec2 d = uv * (1.0 - lens * 0.5 * (1.0 - r2 * 0.5));
	vec2 suv = d * 0.5 + 0.5;
	float ab = aberration * r2;
	vec3 c;
	c.r = texture(screen_tex, suv + vec2(ab, 0.0)).r;
	c.g = texture(screen_tex, suv).g;
	c.b = texture(screen_tex, suv - vec2(ab, 0.0)).b;
	float g = dot(c, vec3(0.299, 0.587, 0.114));
	c = mix(c, vec3(g), desat);
	c += (hash(SCREEN_UV * 900.0 + fract(TIME)) - 0.5) * grain;
	c *= 1.0 - vignette * smoothstep(0.35, 1.5, r2);
	COLOR = vec4(c, 1.0);
}
"""

var rect: ColorRect
var rec_label: Label
var time_label: Label
var elapsed := 0.0


func _ready() -> void:
	layer = 1
	if DisplayServer.get_name() == "headless":
		set_process(false)
		return
	rect = ColorRect.new()
	rect.set_anchors_preset(Control.PRESET_FULL_RECT)
	rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var sh := Shader.new()
	sh.code = SHADER
	var mat := ShaderMaterial.new()
	mat.shader = sh
	rect.material = mat
	add_child(rect)
	rec_label = Label.new()
	rec_label.text = "● REC"
	rec_label.add_theme_color_override("font_color", Color(1, 0.15, 0.15))
	rec_label.position = Vector2(24, 20)
	add_child(rec_label)
	time_label = Label.new()
	time_label.position = Vector2(24, 46)
	time_label.add_theme_color_override("font_color", Color(0.9, 0.95, 0.9))
	add_child(time_label)
	refresh()


func refresh() -> void:
	if rect == null:
		return
	var s: Dictionary = Profile.settings
	var fx: bool = s.bodycam_fx
	rect.visible = fx
	if rect == null:
		return
	var mat := rect.material as ShaderMaterial
	mat.set_shader_parameter("vignette", 0.55 if s.vignette else 0.0)
	rec_label.visible = s.timestamp
	time_label.visible = s.timestamp


func _process(delta: float) -> void:
	elapsed += delta
	rec_label.modulate.a = 1.0 if int(elapsed * 1.5) % 2 == 0 else 0.25
	var t := Time.get_datetime_dict_from_system()
	time_label.text = "CAM-01  %04d-%02d-%02d  %02d:%02d:%02d" % [t.year, t.month, t.day, t.hour, t.minute, t.second]
