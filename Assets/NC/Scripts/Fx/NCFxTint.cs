using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아트 탄환 모양(NC_Bullet·NC_BulletOvercharge의 복제본)을 편 색으로 칠한다. 연출 전용.
/// 붙을 때 꼬리·파티클·빛·메시(기본색·발광색)의 원래 색을 한 번 기억하고, Apply마다
/// "편 색 × 원래 밝기(rgb 최댓값)"로 바꿔 넣는다(알파는 원래 값). 원본 크림색과 곱하지 않아 색이 탁해지지 않고,
/// 발광의 HDR 세기(블룸)는 그대로 남는다. 풀에서 재사용해도 색이 누적되지 않는다.
/// 탄 몸체(M_bullet)는 화면에서 대부분 발광으로 보이므로 _EmissionColor까지 칠해야 색이 보인다.
/// </summary>
public class NCFxTint : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private struct MeshColors
    {
        public MeshRenderer Renderer;
        public int BaseId;       // _BaseColor 또는 _Color, 없으면 -1
        public Color Base;
        public bool HasEmission; // 발광 키워드가 켜진 재질만
        public Color Emission;
    }

    private readonly List<(TrailRenderer trail, Gradient gradient)> _trails = new List<(TrailRenderer, Gradient)>();
    private readonly List<(ParticleSystem particles, ParticleSystem.MinMaxGradient color)> _particles = new List<(ParticleSystem, ParticleSystem.MinMaxGradient)>();
    private readonly List<(Light light, Color color)> _lights = new List<(Light, Color)>();
    private readonly List<MeshColors> _meshes = new List<MeshColors>();
    private MaterialPropertyBlock _block;
    private Color _applied = new Color(-1f, 0f, 0f, 0f);

    private void Awake()
    {
        foreach (TrailRenderer trail in GetComponentsInChildren<TrailRenderer>(true))
        {
            _trails.Add((trail, Copy(trail.colorGradient)));
        }

        foreach (ParticleSystem particles in GetComponentsInChildren<ParticleSystem>(true))
        {
            _particles.Add((particles, particles.main.startColor));
        }

        foreach (Light light in GetComponentsInChildren<Light>(true))
        {
            _lights.Add((light, light.color));
        }

        foreach (MeshRenderer renderer in GetComponentsInChildren<MeshRenderer>(true))
        {
            Material material = renderer.sharedMaterial;
            if (material == null)
            {
                continue;
            }

            MeshColors entry = new MeshColors { Renderer = renderer, BaseId = -1 };
            if (material.HasProperty(BaseColorId))
            {
                entry.BaseId = BaseColorId;
            }
            else if (material.HasProperty(ColorId))
            {
                entry.BaseId = ColorId;
            }

            if (entry.BaseId >= 0)
            {
                entry.Base = material.GetColor(entry.BaseId);
            }

            entry.HasEmission = material.HasProperty(EmissionId) && material.IsKeywordEnabled("_EMISSION");
            if (entry.HasEmission)
            {
                entry.Emission = material.GetColor(EmissionId);
            }

            if (entry.BaseId >= 0 || entry.HasEmission)
            {
                _meshes.Add(entry);
            }
        }
    }

    public void Apply(Color tint)
    {
        if (tint == _applied)
        {
            return; // 같은 색이면 다시 만들지 않는다(연사 중 대부분)
        }

        _applied = tint;

        foreach ((TrailRenderer trail, Gradient gradient) in _trails)
        {
            trail.colorGradient = Tinted(gradient, tint);
        }

        foreach ((ParticleSystem particles, ParticleSystem.MinMaxGradient color) in _particles)
        {
            ParticleSystem.MainModule main = particles.main;
            main.startColor = Tinted(color, tint);
        }

        foreach ((Light light, Color color) in _lights)
        {
            light.color = Recolor(color, tint);
        }

        _block ??= new MaterialPropertyBlock();
        foreach (MeshColors mesh in _meshes)
        {
            mesh.Renderer.GetPropertyBlock(_block);
            if (mesh.BaseId >= 0)
            {
                _block.SetColor(mesh.BaseId, Recolor(mesh.Base, tint));
            }

            if (mesh.HasEmission)
            {
                _block.SetColor(EmissionId, Recolor(mesh.Emission, tint));
            }

            mesh.Renderer.SetPropertyBlock(_block);
        }
    }

    /// <summary>원래 색의 밝기(rgb 최댓값, HDR이면 1 초과)만 남기고 색상은 편 색으로. 알파는 원래 값.</summary>
    private static Color Recolor(Color original, Color tint)
    {
        float brightness = Mathf.Max(original.r, Mathf.Max(original.g, original.b));
        return new Color(tint.r * brightness, tint.g * brightness, tint.b * brightness, original.a);
    }

    private static Gradient Copy(Gradient source)
    {
        Gradient copy = new Gradient();
        copy.SetKeys(source.colorKeys, source.alphaKeys);
        copy.mode = source.mode;
        return copy;
    }

    private static Gradient Tinted(Gradient source, Color tint)
    {
        GradientColorKey[] keys = source.colorKeys;
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i].color = Recolor(keys[i].color, tint);
        }

        Gradient result = new Gradient();
        result.SetKeys(keys, source.alphaKeys);
        result.mode = source.mode;
        return result;
    }

    private static ParticleSystem.MinMaxGradient Tinted(ParticleSystem.MinMaxGradient source, Color tint)
    {
        switch (source.mode)
        {
            case ParticleSystemGradientMode.Color:
                return new ParticleSystem.MinMaxGradient(Recolor(source.color, tint));
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(Recolor(source.colorMin, tint), Recolor(source.colorMax, tint));
            case ParticleSystemGradientMode.TwoGradients:
                return new ParticleSystem.MinMaxGradient(Tinted(source.gradientMin, tint), Tinted(source.gradientMax, tint));
            default: // Gradient, RandomColor
                ParticleSystem.MinMaxGradient result = new ParticleSystem.MinMaxGradient(Tinted(source.gradient, tint));
                result.mode = source.mode;
                return result;
        }
    }
}
