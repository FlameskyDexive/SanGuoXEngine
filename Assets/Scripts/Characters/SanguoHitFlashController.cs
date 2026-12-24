using System;
using System.Collections.Generic;

using XEngine.Runtime;
using XEngine.Runtime.Rendering;
using XEngine.Vector;

namespace SanGuoXEngine.Characters;

/// <summary>
/// Zero-allocation per-character Hit-Flash and Musou Flow-Light driver using
/// <see cref="MaterialPropertyBlock"/> so shared hero/Boss materials stay immutable and instanced.
/// </summary>
public sealed class SanguoHitFlashController : MonoBehaviour
{
    public Float4 FlashColor = new(1.0f, 0.84f, 0.58f, 1.0f);
    public float DefaultDuration = 0.065f;
    public float DefaultIntensity = 0.14f;
    /// <summary>Minimum interval between full flashes so rapid 4-hero hits never wash Boss LvBu solid white.</summary>
    public float MinFlashCooldown = 0.32f;

    private readonly List<SkinnedMeshRenderer> _skinnedRenderers = new(8);
    private readonly List<MeshRenderer> _meshRenderers = new(8);
    private MaterialPropertyBlock? _mpb;
    private float _remaining;
    private float _duration;
    private float _peakIntensity;
    private float _cooldownRemaining;
    private float _flowIntensity;
    private bool _renderersCached;
    private bool _dirty;

    public float CurrentFlashIntensity => _duration > 0f && _remaining > 0f
        ? _peakIntensity * (_remaining / _duration)
        : 0f;

    public float FlowIntensity
    {
        get => _flowIntensity;
        set
        {
            if (MathF.Abs(_flowIntensity - value) > 1e-4f)
            {
                _flowIntensity = MathF.Max(0f, value);
                _dirty = true;
            }
        }
    }

    public void RefreshRenderers()
    {
        _skinnedRenderers.Clear();
        _meshRenderers.Clear();
        if (GameObject == null) return;
        foreach (SkinnedMeshRenderer smr in GameObject.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true))
            _skinnedRenderers.Add(smr);
        foreach (MeshRenderer mr in GameObject.GetComponentsInChildren<MeshRenderer>(includeInactive: true))
            _meshRenderers.Add(mr);
        _renderersCached = true;
    }

    public void TriggerFlash(float duration = -1f, float intensity = -1f, Float4? color = null)
    {
        if (_cooldownRemaining > 0f && intensity <= 0f)
            return;
        _duration = duration > 0f ? duration : DefaultDuration;
        _remaining = _duration;
        _peakIntensity = intensity > 0f ? intensity : DefaultIntensity;
        _cooldownRemaining = MinFlashCooldown;
        if (color.HasValue)
            FlashColor = color.Value;
        _dirty = true;
        ApplyBlock();
    }

    public override void Update()
    {
        Step(Time.DeltaTime);
    }

    public void Step(float deltaTime)
    {
        float dt = MathF.Max(0f, deltaTime);
        if (_cooldownRemaining > 0f)
            _cooldownRemaining = MathF.Max(0f, _cooldownRemaining - dt);
        if (_remaining > 0f)
        {
            _remaining = MathF.Max(0f, _remaining - dt);
            _dirty = true;
        }
        if (_dirty)
            ApplyBlock();
    }

    private void ApplyBlock()
    {
        if (!_renderersCached)
            RefreshRenderers();
        _mpb ??= new MaterialPropertyBlock();
        _mpb.SetFloat("_HitFlashIntensity", CurrentFlashIntensity);
        _mpb.SetVector("_HitFlashColor", FlashColor);
        _mpb.SetFloat("_FlowIntensity", _flowIntensity);

        for (int i = 0; i < _skinnedRenderers.Count; i++)
            _skinnedRenderers[i].SetPropertyBlock(_mpb);
        for (int i = 0; i < _meshRenderers.Count; i++)
            _meshRenderers[i].SetPropertyBlock(_mpb);
        _dirty = false;
    }
}
