using System;
using System.Collections.Generic;

using XEngine.BoneCloth;
using XEngine.Runtime;
using XEngine.Vector;

namespace SanGuoXEngine.Characters;

/// <summary>
/// Commercial hero rig configuration (Node S3.2): binds real weapon/VFX sockets, attaches
/// hardened Bone Cloth component <see cref="BoneClothComponent"/> onto each hero's authored cape/plume/beard/ribbon
/// bone chains (LiuBei, GuanYu, ZhangFei, ZhaoYun, LvBu) with thigh/torso capsule colliders and
/// ground plane contact, and installs <see cref="SanguoHitFlashController"/>.
/// </summary>
public sealed class SanguoHeroRigConfig : MonoBehaviour
{
    public string HeroKey = string.Empty;
    public Transform? RightWeaponSocket;
    public Transform? LeftWeaponSocket;
    public Transform? EffectCenterSocket;
    public Transform? HeadSocket;
    public BoneClothComponent? ClothComponent;
    public SanguoHitFlashController? HitFlash;
    public int ConfiguredClothRootCount;

    private static readonly string[] FacialExcludeTokens =
    [
        "ya_s", "xiaba", "mei", "qiu", "pi_", "_z_", "eye", "mouth", "brow", "jaw",
        "_r_y", "_l_y", "_r_sp", "_l_sp", "_r_m", "_l_m", "_r_xp", "_l_xp"
    ];

    private static readonly string[] PreferredClothTokens =
    [
        "toufa", "huzi", "toudai", "bianzi", "_t_h_", "_t_d_", "_t_q_", "bone330",
        "cape", "cloth", "skirt", "plume", "ribbon", "pifeng", "qun", "bone02", "bone16"
    ];

    public static SanguoHeroRigConfig ConfigureHeroRig(GameObject heroRoot, string? heroNameHint = null)
    {
        if (heroRoot == null) throw new ArgumentNullException(nameof(heroRoot));

        var config = heroRoot.GetComponent<SanguoHeroRigConfig>() ?? heroRoot.AddComponent<SanguoHeroRigConfig>();
        config.HeroKey = !string.IsNullOrEmpty(heroNameHint) ? heroNameHint : heroRoot.Name;

        // 1. Discover weapon & VFX sockets
        config.RightWeaponSocket = FindBoneByAnyName(heroRoot.Transform, "node_right_weapon", "Weapon_R", "Bip001 R Hand");
        config.LeftWeaponSocket = FindBoneByAnyName(heroRoot.Transform, "node_left_weapon", "Weapon_L", "Bip001 L Hand");
        config.EffectCenterSocket = FindBoneByAnyName(heroRoot.Transform, "node_effect_c", "Bip001 Spine2", "Bip001 Spine1");
        config.HeadSocket = FindBoneByAnyName(heroRoot.Transform, "node_head", "Bip001 Head");

        // 2. Discover authentic cape/plume/skirt/beard/ribbon bone chain roots (depth >= 2, non-facial)
        var clothRoots = DiscoverClothChainRoots(heroRoot.Transform, config.HeroKey);
        config.ConfiguredClothRootCount = clothRoots.Count;

        if (clothRoots.Count > 0)
        {
            BoneClothComponent cloth = heroRoot.GetComponent<BoneClothComponent>() ?? heroRoot.AddComponent<BoneClothComponent>();
            cloth.FixedTimestep = 1f / 90f;
            cloth.MaxSubsteps = 4;
            cloth.TeleportDistance = 1.5f;
            cloth.ConstraintIterations = 3;
            cloth.Damping = 2.6f;
            cloth.Stiffness = config.HeroKey.Contains("LvBu", StringComparison.OrdinalIgnoreCase) ? 0.22f : 0.30f;
            cloth.MaxAngleDegrees = config.HeroKey.Contains("LvBu", StringComparison.OrdinalIgnoreCase) ? 72f : 62f;
            cloth.EnableLateralConstraints = true;
            cloth.LateralStiffness = 0.45f;
            cloth.LodBlendDistance = 25f;
            cloth.LodDisableDistance = 38f;
            cloth.Wind.Direction = new Float3(0.85f, 0.06f, 0.52f);
            cloth.Wind.Strength = 1.15f;
            cloth.Wind.Turbulence = 0.65f;
            cloth.Wind.Frequency = 1.35f;
            cloth.Wind.DepthWeight = 0.55f;

            for (int i = 0; i < clothRoots.Count; i++)
                cloth.AddRootBone(clothRoots[i]);

            // Attach thigh & torso capsule colliders + ground contact plane
            Transform? lThigh = FindBoneByAnyName(heroRoot.Transform, "Bip001 L Thigh");
            if (lThigh != null)
            {
                cloth.AddCapsuleCollider(new ClothCapsuleCollider
                {
                    Bone = lThigh,
                    PointA = new Float3(0f, 0f, 0f),
                    PointB = new Float3(0f, -0.42f, 0f),
                    RadiusStart = 0.13f,
                    RadiusEnd = 0.10f,
                });
            }

            Transform? rThigh = FindBoneByAnyName(heroRoot.Transform, "Bip001 R Thigh");
            if (rThigh != null)
            {
                cloth.AddCapsuleCollider(new ClothCapsuleCollider
                {
                    Bone = rThigh,
                    PointA = new Float3(0f, 0f, 0f),
                    PointB = new Float3(0f, -0.42f, 0f),
                    RadiusStart = 0.13f,
                    RadiusEnd = 0.10f,
                });
            }

            Transform? torso = FindBoneByAnyName(heroRoot.Transform, "Bip001 Spine1", "Bip001 Spine");
            if (torso != null)
            {
                cloth.AddCapsuleCollider(new ClothCapsuleCollider
                {
                    Bone = torso,
                    PointA = new Float3(0f, 0.25f, 0f),
                    PointB = new Float3(0f, -0.22f, 0f),
                    RadiusStart = 0.20f,
                    RadiusEnd = 0.18f,
                });
            }

            cloth.AddPlaneCollider(new ClothPlaneCollider
            {
                Bone = heroRoot.Transform,
                Point = new Float3(0f, 0.03f, 0f),
                Normal = Float3.UnitY,
            });

            cloth.Initialize();
            config.ClothComponent = cloth;
        }

        // 3. Attach zero-alloc MPB HitFlash controller
        var flash = heroRoot.GetComponent<SanguoHitFlashController>() ?? heroRoot.AddComponent<SanguoHitFlashController>();
        flash.RefreshRenderers();
        config.HitFlash = flash;

        return config;
    }

    public static List<Transform> DiscoverClothChainRoots(Transform root, string heroKey)
    {
        var results = new List<Transform>(16);
        var stack = new Stack<Transform>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            Transform current = stack.Pop();
            bool isBipParent = current.Parent != null && IsSkeletonAnchor(current.Parent.GameObject.Name);
            string name = current.GameObject.Name;

            if (isBipParent && IsClothChainCandidate(name, current, heroKey))
            {
                results.Add(current);
                continue; // Do not descend into children of an accepted cloth chain root
            }

            for (int i = current.ChildCount - 1; i >= 0; i--)
                stack.Push(current.GetChild(i));
        }

        return results;
    }

    private static bool IsSkeletonAnchor(string name)
        => name.StartsWith("Bip00", StringComparison.OrdinalIgnoreCase);

    private static bool IsClothChainCandidate(string name, Transform node, string heroKey)
    {
        if (name.StartsWith("Bip00", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("node_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("Hero_", StringComparison.OrdinalIgnoreCase))
            return false;

        int depth = MeasureChainDepth(node);
        if (depth < 2)
            return false;

        string lower = name.ToLowerInvariant();
        for (int i = 0; i < FacialExcludeTokens.Length; i++)
        {
            if (lower.Contains(FacialExcludeTokens[i], StringComparison.Ordinal))
                return false;
        }

        for (int i = 0; i < PreferredClothTokens.Length; i++)
        {
            if (lower.Contains(PreferredClothTokens[i], StringComparison.Ordinal))
                return true;
        }

        // Any secondary non-Bip Bone chain attached to Bip001 Pelvis/Spine/Head with >= 3 links
        // (e.g. cape panels, waist sashes, LvBu plumes).
        return depth >= 3 && lower.StartsWith("bone", StringComparison.Ordinal);
    }

    private static int MeasureChainDepth(Transform node)
    {
        int depth = 1;
        Transform cursor = node;
        while (cursor.ChildCount > 0 && depth < 16)
        {
            cursor = cursor.GetChild(0);
            depth++;
        }
        return depth;
    }

    public static Transform? FindBoneByAnyName(Transform root, params string[] names)
    {
        for (int n = 0; n < names.Length; n++)
        {
            Transform? found = FindBoneRecursive(root, names[n]);
            if (found != null)
                return found;
        }
        return null;
    }

    private static Transform? FindBoneRecursive(Transform current, string targetName)
    {
        if (string.Equals(current.GameObject.Name, targetName, StringComparison.OrdinalIgnoreCase))
            return current;
        for (int i = 0; i < current.ChildCount; i++)
        {
            Transform? found = FindBoneRecursive(current.GetChild(i), targetName);
            if (found != null)
                return found;
        }
        return null;
    }
}
