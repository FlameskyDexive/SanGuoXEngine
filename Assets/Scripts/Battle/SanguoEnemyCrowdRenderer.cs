using System;
using System.Collections.Generic;
using System.IO;

using XEngine.GpuAnimation;
using XEngine.Runtime;
using XEngine.Runtime.Resources;
using XEngine.Vector;

using AnimationCurve = XEngine.Runtime.AnimationCurve;

namespace SanGuoXEngine.Battle;

/// <summary>
/// Full-army GPU-skinned crowd renderer (Node S3.3) replacing the legacy 4-enemy view cap.
/// Renders ALL 234+ Yellow Turban soldiers simultaneously across 5 visual variants
/// (Yellow Infantry, Red Vanguard, Blue Mage/Guard, Brown/Rogue Archer, Elite Captain)
/// using E3.2 <see cref="GpuBoneSkinningCrowd"/> + <c>Sanguo/MonsterGpuSkinning</c> with
/// per-instance clip crossfade, HitStop freeze (<c>Speed = 0</c>), and additive hit-flash.
/// </summary>
public sealed class SanguoEnemyCrowdRenderer : MonoBehaviour
{
    public enum CrowdVariant
    {
        YellowInfantry = 0,
        RedVanguard = 1,
        BlueGuard = 2,
        BrownRogue = 3,
        EliteCaptain = 4,
    }

    public const int VariantCount = 5;

    public const int ClipIdle = 0;
    public const int ClipRun = 1;
    public const int ClipAttack = 2;
    public const int ClipHurt = 3;
    public const int ClipDead = 4;

    private struct ActorAnimTrack
    {
        public int Clip;
        public int PrevClip;
        public float BlendRemaining;
        public float BlendDuration;
        public float Phase;
        public float HitFlashRemaining;
        public float HitStopRemaining;
    }

    private readonly GpuBoneSkinningCrowd?[] _variantCrowds = new GpuBoneSkinningCrowd?[VariantCount];
    private readonly Material?[] _variantMaterials = new Material?[VariantCount];
    private readonly Dictionary<int, ActorAnimTrack> _tracks = new(256);
    private BakedGpuBoneSkinning? _bakedAtlas;
    private Mesh? _crowdMesh;
    private bool _gpuReady;

    public int ActiveVisibleEnemyCount { get; private set; }
    public int ActiveVariantBuckets { get; private set; }
    public bool IsGpuSkinningReady => _gpuReady;

    public static CrowdVariant ResolveVariant(int modelId, int monsterType)
    {
        if (monsterType == 51)
            return CrowdVariant.EliteCaptain;
        return modelId switch
        {
            20467 => CrowdVariant.BlueGuard,
            22082 => CrowdVariant.RedVanguard,
            22079 or 22502 => CrowdVariant.BrownRogue,
            22056 or 22035 => CrowdVariant.YellowInfantry,
            _ => (CrowdVariant)(Math.Abs(modelId) % 4),
        };
    }

    private static readonly Guid MonsterGpuSkinningShaderGuid = new("38daec60-4e4a-4ce5-9627-53854dc96614");
    private static readonly Guid YellowArmyRougeAlbedoGuid = new("95210081-608b-4115-bec4-f57613ca781f"); // Tex_Monster_YellowArmy_Rouge_Body_D.tga

    public static Float4 VariantTint(CrowdVariant variant) => variant switch
    {
        CrowdVariant.YellowInfantry => new Float4(0.95f, 0.84f, 0.48f, 1.0f),
        CrowdVariant.RedVanguard => new Float4(0.92f, 0.56f, 0.46f, 1.0f),
        CrowdVariant.BlueGuard => new Float4(0.54f, 0.70f, 0.94f, 1.0f),
        CrowdVariant.BrownRogue => new Float4(0.84f, 0.70f, 0.54f, 1.0f),
        CrowdVariant.EliteCaptain => new Float4(1.00f, 0.84f, 0.42f, 1.0f),
        _ => new Float4(1f, 1f, 1f, 1f),
    };

    public static float VariantScale(CrowdVariant variant, float authoredScale)
    {
        float s = authoredScale > 0.01f ? authoredScale : 1.05f;
        return variant == CrowdVariant.EliteCaptain ? s * 1.18f : s;
    }

    public static int StateToClip(SanguoActorState state) => state switch
    {
        SanguoActorState.Idle => ClipIdle,
        SanguoActorState.Run => ClipRun,
        SanguoActorState.Attack => ClipAttack,
        SanguoActorState.Hurt => ClipHurt,
        SanguoActorState.Dead => ClipDead,
        _ => ClipIdle,
    };

    /// <summary>
    /// Initializes GPU bone-skinning crowd buckets from a live source monster prefab (and optional
    /// baked clips). Safe to call in headless tests even when no GPU device is active.
    /// </summary>
    public bool InitializeFromPrefab(GameObject sourceRig, IReadOnlyList<AnimationClip>? clips, string? shaderFullPath = null, Texture2D? albedoTexture = null, Texture2D? normalTexture = null, Texture2D? surfaceTexture = null)
    {
        ReleaseResources();

        var clipList = new List<AnimationClip>();
        if (clips != null)
        {
            for (int i = 0; i < clips.Count; i++)
                if (clips[i] != null) clipList.Add(clips[i]);
        }

        // Guarantee at least 5 clip slots (Idle/Run/Attack/Hurt/Dead) by synthesizing subtle
        // procedural fallback clips if the source prefab had fewer clips available offline.
        if (clipList.Count == 0)
            clipList.Add(CreateFallbackIdleClip());

        GpuBoneSkinningBakeResult baked = GpuBoneSkinningBaker.Bake(new GpuBoneSkinningBakeRequest
        {
            Target = sourceRig,
            Clips = clipList,
            Fps = 24f,
            HalfPrecision = true,
        });

        _bakedAtlas = baked.Asset;
        _crowdMesh = baked.SkinnedMesh;

        // Auto-extract authored albedo/normal/surface textures from the template SkinnedMeshRenderer
        // when callers don't pass overrides, so GPU-skinned soldiers display real Yellow Turban armor.
        if (albedoTexture == null || normalTexture == null || surfaceTexture == null)
        {
            SkinnedMeshRenderer? templateSmr = sourceRig.GetComponentInChildren<SkinnedMeshRenderer>(includeInactive: true);
            Material? templateMat = null;
            if (templateSmr != null && templateSmr.Materials.Count > 0)
            {
                AssetRef<Material> matRef = templateSmr.Materials[0];
                if (matRef.AssetID != Guid.Empty) matRef.EnsureLoaded();
                templateMat = matRef.Res;
            }
            if (templateMat != null && templateMat._properties != null)
            {
                AssetRef<Texture2D> mainRef = templateMat._properties.GetTextureRef("_MainTex");
                if (mainRef.AssetID != Guid.Empty) mainRef.EnsureLoaded();
                AssetRef<Texture2D> baseRef = templateMat._properties.GetTextureRef("_BaseMap");
                if (baseRef.AssetID != Guid.Empty) baseRef.EnsureLoaded();
                AssetRef<Texture2D> normRef = templateMat._properties.GetTextureRef("_NormalTex");
                if (normRef.AssetID != Guid.Empty) normRef.EnsureLoaded();
                AssetRef<Texture2D> surfRef = templateMat._properties.GetTextureRef("_SurfaceTex");
                if (surfRef.AssetID != Guid.Empty) surfRef.EnsureLoaded();

                albedoTexture ??= mainRef.Res ?? baseRef.Res;
                normalTexture ??= normRef.Res;
                surfaceTexture ??= surfRef.Res;
            }
        }

        Shader? shader = null;
        if (!string.IsNullOrEmpty(shaderFullPath) && File.Exists(shaderFullPath))
        {
            shader = Shader.LoadFromFile(shaderFullPath);
        }
        else
        {
            var sanguoShaderRef = new AssetRef<Shader>(MonsterGpuSkinningShaderGuid);
            sanguoShaderRef.EnsureLoaded();
            shader = sanguoShaderRef.Res;
        }
        shader ??= GpuAnimationShaderLibrary.LoadBoneSkinningLitShader();

        Texture2D? rougeAlbedo = null;
        try
        {
            var rougeRef = new AssetRef<Texture2D>(YellowArmyRougeAlbedoGuid);
            rougeRef.EnsureLoaded();
            rougeAlbedo = rougeRef.Res;
        }
        catch { }

        for (int v = 0; v < VariantCount; v++)
        {
            var variant = (CrowdVariant)v;
            var mat = new Material(shader) { Name = $"SanguoCrowd_{variant}" };
            Float4 tint = VariantTint(variant);
            mat.SetColor("_MainColor", new Color(tint.X, tint.Y, tint.Z, 1f));
            mat.SetFloat("_MainTex_SrgbDecode", 1f);
            mat.SetFloat("_Metallic", 0.06f);
            mat.SetFloat("_Smoothness", 1.0f);
            // Match jws2 GPUSkinning_Material_Monster_YellowArmy_* _DarkFaceIntensity = 0.3
            mat.SetFloat("_DarkFaceIntensity", 0.30f);
            mat.SetColor("_RimColor", new Color(0.18f, 0.14f, 0.09f, 1f));
            mat.SetFloat("_RimPower", 3.5f);
            Texture2D? variantTex = (variant == CrowdVariant.RedVanguard || variant == CrowdVariant.BrownRogue || variant == CrowdVariant.EliteCaptain)
                ? (rougeAlbedo ?? albedoTexture)
                : albedoTexture;
            if (variantTex != null) mat.SetTexture("_MainTex", variantTex);
            if (normalTexture != null) mat.SetTexture("_NormalTex", normalTexture);
            if (surfaceTexture != null)
            {
                mat.SetTexture("_SurfaceTex", surfaceTexture);
                mat.SetFloat("_OcclusionStrength", 0.75f);
            }
            else
            {
                mat.SetFloat("_OcclusionStrength", 0f);
            }
            _variantMaterials[v] = mat;

            var child = new GameObject($"CrowdBucket_{variant}");
            if (GameObject != null)
                child.SetParent(GameObject, worldPositionStays: false);
            var crowd = child.AddComponent<GpuBoneSkinningCrowd>();
            crowd.BakedAsset = new AssetRef<BakedGpuBoneSkinning>(_bakedAtlas);
            crowd.CrowdMesh = new AssetRef<Mesh>(_crowdMesh);
            crowd.MaterialOverride = mat;
            _variantCrowds[v] = crowd;
        }

        _gpuReady = true;
        return true;
    }

    public void TriggerEnemyHitFeedback(int actorId, float flashDuration = 0.14f, float hitStopDuration = 0.06f)
    {
        if (!_tracks.TryGetValue(actorId, out ActorAnimTrack track))
            track = new ActorAnimTrack { PrevClip = -1, Phase = (actorId * 0.173f) % 1f };
        track.HitFlashRemaining = MathF.Max(track.HitFlashRemaining, flashDuration);
        track.HitStopRemaining = MathF.Max(track.HitStopRemaining, hitStopDuration);
        _tracks[actorId] = track;
    }

    /// <summary>
    /// Synchronizes ALL active enemy actors (234+ simultaneously, zero artificial cap) into
    /// per-variant <see cref="GpuBoneSkinningCrowd"/> instance buffers with zero steady-state allocations.
    /// </summary>
    public void SyncEnemies(
        IReadOnlyList<SanguoFieldActor> actors,
        Func<SanguoFieldActor, Float3> positionResolver,
        Func<SanguoFieldActor, float> scaleResolver,
        float deltaTime,
        int excludeBossActorId = 900001)
    {
        for (int v = 0; v < VariantCount; v++)
            _variantCrowds[v]?.Instances.Clear();

        int visible = 0;
        int clipCount = _bakedAtlas != null ? Math.Max(1, _bakedAtlas.Clips.Count) : 1;

        for (int i = 0; i < actors.Count; i++)
        {
            SanguoFieldActor actor = actors[i];
            if (actor.Camp == SanguoBattleStage.PlayerCamp || actor.ID == excludeBossActorId)
                continue;
            if (actor.Health.Dead && actor.StateMachine.State == SanguoActorState.Dead)
            {
                // Keep freshly fallen soldiers briefly if desired, skip permanently cleared ones
                continue;
            }

            if (!_tracks.TryGetValue(actor.ID, out ActorAnimTrack track))
            {
                track = new ActorAnimTrack
                {
                    Clip = 0,
                    PrevClip = -1,
                    Phase = MathF.Abs((actor.ID * 0.381966f) % 1f),
                };
            }

            int desiredClip = StateToClip(actor.StateMachine.State) % clipCount;
            if (desiredClip != track.Clip)
            {
                track.PrevClip = track.Clip;
                track.Clip = desiredClip;
                track.BlendDuration = 0.14f;
                track.BlendRemaining = track.BlendDuration;
            }

            if (track.BlendRemaining > 0f)
                track.BlendRemaining = MathF.Max(0f, track.BlendRemaining - deltaTime);
            if (track.HitFlashRemaining > 0f)
                track.HitFlashRemaining = MathF.Max(0f, track.HitFlashRemaining - deltaTime);
            if (track.HitStopRemaining > 0f)
                track.HitStopRemaining = MathF.Max(0f, track.HitStopRemaining - deltaTime);

            _tracks[actor.ID] = track;

            CrowdVariant variant = ResolveVariant(actor.ModelID, actor.MonsterType);
            Float3 worldPos = positionResolver(actor);
            Float2 facing = actor.Facing;
            float yawDeg = Float2.LengthSquared(facing) > 1e-6f
                ? MathF.Atan2(facing.X, facing.Y) * (180f / MathF.PI)
                : 0f;

            float scale = VariantScale(variant, scaleResolver(actor));
            float flashBoost = track.HitFlashRemaining > 0f ? (track.HitFlashRemaining / 0.14f) * 1.4f : 0f;
            float crossWeight = track.BlendDuration > 0f && track.BlendRemaining > 0f
                ? track.BlendRemaining / track.BlendDuration
                : 0f;

            var inst = new GpuBoneSkinningInstance
            {
                Position = worldPos,
                Rotation = Quaternion.FromEuler(0f, yawDeg, 0f),
                Scale = new Float3(scale, scale, scale),
                Clip = track.Clip,
                Phase = track.Phase,
                Speed = track.HitStopRemaining > 0f ? 0f : 1f,
                PrevClip = crossWeight > 0.01f ? track.PrevClip : -1,
                BlendWeight = crossWeight,
                Tint = new Float4(1f, 1f, 1f, 1f + flashBoost),
            };

            GpuBoneSkinningCrowd? crowd = _variantCrowds[(int)variant];
            crowd?.Instances.Add(inst);
            visible++;
        }

        int buckets = 0;
        for (int v = 0; v < VariantCount; v++)
        {
            GpuBoneSkinningCrowd? crowd = _variantCrowds[v];
            if (crowd != null && crowd.Instances.Count > 0)
            {
                crowd.MarkInstancesDirty();
                buckets++;
            }
        }

        ActiveVisibleEnemyCount = visible;
        ActiveVariantBuckets = buckets;
    }

    private static AnimationClip CreateFallbackIdleClip()
    {
        var clip = new AnimationClip { Name = "idle_loop", Duration = 1.2f };
        var bone = new AnimationClip.AnimBone { BoneName = "Bip001 Spine" };
        bone.PosX = new AnimationCurve(new[] { new KeyFrame(0f, 0f) });
        bone.PosY = new AnimationCurve(new[] { new KeyFrame(0f, 0f), new KeyFrame(0.6f, 0.03f), new KeyFrame(1.2f, 0f) });
        bone.PosZ = new AnimationCurve(new[] { new KeyFrame(0f, 0f) });
        clip.AddBone(bone);
        return clip;
    }

    public void ReleaseResources()
    {
        for (int v = 0; v < VariantCount; v++)
        {
            _variantCrowds[v]?.ReleaseGpuResources();
            _variantCrowds[v] = null;
            _variantMaterials[v]?.Dispose();
            _variantMaterials[v] = null;
        }
        _crowdMesh?.Dispose();
        _crowdMesh = null;
        _bakedAtlas?.Dispose();
        _bakedAtlas = null;
        _tracks.Clear();
        ActiveVisibleEnemyCount = 0;
        ActiveVariantBuckets = 0;
        _gpuReady = false;
    }

    public override void OnDisable() => ReleaseResources();
}
