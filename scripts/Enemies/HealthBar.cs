using Godot;

namespace GravedustGulch;

/// <summary>
/// Little billboard health bar above a zombie. In the default "OnDamage" mode it pops up when the
/// zombie is hit and fades out once it hasn't been hurt for <see cref="VisibleTime"/> seconds.
/// All bars share one shader material (shaders/health_bar.gdshader); fill and opacity are
/// per-instance uniforms, so a big horde stays cheap.
/// </summary>
public partial class HealthBar : MeshInstance3D
{
    public const float VisibleTime = 5f;
    public const float FadeTime = 0.6f;

    private static ShaderMaterial _material;
    private static QuadMesh _mesh, _bossMesh;

    private float _timer;        // time left fully visible + fading
    private float _shownRatio = -1f;
    private float _shownAlpha = -1f;
    private float _displayRatio = 1f; // eased toward the real value for a quick "drain" look

    public static HealthBar Create(bool boss)
    {
        _material ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/health_bar.gdshader") };
        _mesh ??= new QuadMesh { Size = new Vector2(0.9f, 0.11f) };
        _bossMesh ??= new QuadMesh { Size = new Vector2(2.2f, 0.2f) };
        return new HealthBar
        {
            Mesh = boss ? _bossMesh : _mesh,
            MaterialOverride = _material,
            CastShadow = ShadowCastingSetting.Off,
            Visible = false,
        };
    }

    /// <summary>Called when the zombie takes damage.</summary>
    public void OnDamaged() => _timer = VisibleTime + FadeTime;

    public void Tick(float dt, float ratio)
    {
        ratio = Mathf.Clamp(ratio, 0f, 1f);
        float alpha;
        switch (Settings.HealthBars)
        {
            case HealthBarMode.Off:
                alpha = 0f;
                break;
            case HealthBarMode.Always:
                alpha = 1f;
                break;
            default:
                _timer = Mathf.Max(0f, _timer - dt);
                alpha = Mathf.Clamp(_timer / FadeTime, 0f, 1f);
                break;
        }

        Visible = alpha > 0.001f;
        if (!Visible)
        {
            _displayRatio = ratio;
            return;
        }

        _displayRatio = Mathf.MoveToward(_displayRatio, ratio, dt * 1.5f);
        if (_displayRatio < ratio) _displayRatio = ratio; // healing snaps up
        if (Mathf.Abs(_displayRatio - _shownRatio) > 0.002f)
        {
            _shownRatio = _displayRatio;
            SetInstanceShaderParameter("ratio", _shownRatio);
        }
        if (Mathf.Abs(alpha - _shownAlpha) > 0.01f)
        {
            _shownAlpha = alpha;
            SetInstanceShaderParameter("opacity", _shownAlpha);
        }
    }
}
