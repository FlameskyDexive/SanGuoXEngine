using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

using SanGuoXEngine.Battle;

using XEngine.Hudmesh;
using XEngine.Runtime;
using RuntimeAnimationCurve = XEngine.Runtime.AnimationCurve;
using XEngine.Runtime.Resources;
using XEngine.Vector;
using Vec2 = XEngine.Vector.Float2;

namespace SanGuoXEngine.UI;

internal sealed class SanguoHudMeshSpriteEntry
{
    [JsonPropertyName("guid")] public string Guid { get; set; } = string.Empty;
    [JsonPropertyName("path")] public string Path { get; set; } = string.Empty;
}

internal sealed class SanguoHudMeshManifest
{
    [JsonPropertyName("version")] public int Version { get; set; }
    [JsonPropertyName("sprites")] public Dictionary<string, SanguoHudMeshSpriteEntry> Sprites { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    [JsonPropertyName("hurtFontAtlasSprite")] public string HurtFontAtlasSprite { get; set; } = "NewHurtText_0";
    [JsonPropertyName("hurtFontIndex")] public string HurtFontIndex { get; set; } = string.Empty;
}

/// <summary>
/// Commercial jws2 world-space HUD bridge over <c>com.xengine.hudmesh</c>:
/// <list type="bullet">
///   <item>Registers authentic jws2 blood bar chrome (<c>Battle_HpBg_General</c>,
///         <c>Battle_Strip_Green/Blue/Orange/Red_Small</c>, <c>Point_Enemy_General</c>) and the
///         20-glyph calligraphic <c>NewHurtText_0.png</c> atlas on a single GPU draw call.</item>
///   <item>Configures 4 authentic jws2 <see cref="HudNumberMode.DigitAtlas"/> floating number styles
///         (normal hit silver, <c>暴</c> gold-orange crit, crimson hero hurt, emerald heal).</item>
///   <item>Maintains a zero-allocation pool of position-driven overhead blood bars for nearby and
///         recently damaged GPU-crowd Yellow Turban soldiers.</item>
/// </list>
/// </summary>
public sealed class SanguoHudMeshBridge
{
    public const int StyleNormalHit = 0;
    public const int StyleCritHit = 1;
    public const int StyleHeroHurt = 2;
    public const int StyleHeal = 3;

    public const int MaxCrowdBloodBars = 14;
    public const float CrowdBarMaxRange = 18.5f;

    private static readonly Vec2[] ScatterPattern =
    [
        new(-0.58f, 0.14f), new(0.54f, 0.42f), new(-0.24f, 0.68f), new(0.66f, 0.16f),
        new(0.14f, 0.52f), new(-0.68f, 0.44f), new(0.38f, 0.76f), new(-0.36f, 0.12f),
    ];

    private sealed class CrowdBarSlot
    {
        public Hud? Hud;
        public SanguoFieldActor? Actor;
        public float LastPercent = -1f;
        public bool Visible;
    }

    private readonly CrowdBarSlot[] _crowdSlots = new CrowdBarSlot[MaxCrowdBloodBars];
    private readonly SanguoFieldActor?[] _candidateActors = new SanguoFieldActor?[MaxCrowdBloodBars];
    private readonly float[] _candidateScores = new float[MaxCrowdBloodBars];
    private readonly Dictionary<string, Texture2D> _loadedTextures = new(StringComparer.OrdinalIgnoreCase);

    private HudManager? _manager;
    private int _scatterIndex;
    private long _nextCrowdHudId = 900_000L;

    public int LoadedSpriteCount { get; private set; }
    public int LoadedHurtGlyphCount { get; private set; }
    public int ActiveCrowdBarCount { get; private set; }

    public HudManager InitializeHudManager()
    {
        HudSpriteTable table = BuildSpriteTable(out int spriteCount, out int glyphCount);
        LoadedSpriteCount = spriteCount;
        LoadedHurtGlyphCount = glyphCount;

        HudManager manager = HudManager.Init(table);
        manager.RenderFrameInterval = 1;
        manager.OccludeByScene = false;
        manager.PixelsPerUnit = HudManager.DefaultPixelsPerUnit;
        manager.ReferenceDistance = 15.0f;
        manager.MinDistanceScale = 0.72f;
        manager.MaxDistanceScale = 1.85f;
        manager.ChangeConfig(BuildConfig());
        _manager = manager;

        for (int i = 0; i < _crowdSlots.Length; i++)
            _crowdSlots[i] = new CrowdBarSlot();

        return manager;
    }

    public static HudmeshConfig BuildConfig()
    {
        HudmeshConfig cfg = HudmeshConfig.CreateDefault();
        cfg.Name = "SanguoJwsHudmeshConfig";
        cfg.SpriteLineGap = 4f;
        cfg.TextLineGap = 5f;

        cfg.Blood.BackgroundSprite = "Blood_bg";
        cfg.Blood.FillSpriteBase = "_Fill_";
        cfg.Blood.BarSize = new Vec2(108f, 16f);
        cfg.Blood.FillSize = new Vec2(98f, 9f);
        cfg.Blood.FillOffset = new Vec2(5f, 3.5f);
        cfg.Blood.Axis = HudFillAxis.Horizontal;
        cfg.Blood.Reverse = false;
        cfg.Blood.Align = HudAlignment.Middle;

        cfg.NumberStyles.Clear();

        // Style 0: Normal Enemy Hit — crisp calligraphic white-silver -> warm ivory gradient
        cfg.NumberStyles.Add(new HudNumberStyle
        {
            Mode = HudNumberMode.DigitAtlas,
            Prefix = 'j',
            PrefixGlyph = string.Empty,
            Gap = -5,
            Sign = false,
            Align = HudAlignment.Middle,
            Color = new Color(1.00f, 0.99f, 0.95f, 1.0f),
            BottomColor = new Color(0.84f, 0.80f, 0.72f, 1.0f),
            MoveCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 0.16f),
                new KeyFrame(0.22f, 0.76f),
                new KeyFrame(0.65f, 1.12f),
                new KeyFrame(0.92f, 1.38f),
            ]),
            AlphaCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 1.0f),
                new KeyFrame(0.64f, 1.0f),
                new KeyFrame(0.92f, 0.0f),
            ]),
            ScaleCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 0.68f),
                new KeyFrame(0.08f, 1.08f),
                new KeyFrame(0.20f, 0.84f),
                new KeyFrame(0.92f, 0.72f),
            ]),
        });

        // Style 1: Critical Enemy Hit — jws2 '暴' emblem + blazing gold -> fiery vermilion gradient
        cfg.NumberStyles.Add(new HudNumberStyle
        {
            Mode = HudNumberMode.DigitAtlas,
            Prefix = 'j',
            PrefixGlyph = "jws_C",
            Gap = -5,
            Sign = false,
            Align = HudAlignment.Middle,
            Color = new Color(1.00f, 0.95f, 0.34f, 1.0f),
            BottomColor = new Color(1.00f, 0.36f, 0.06f, 1.0f),
            MoveCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 0.24f),
                new KeyFrame(0.24f, 1.08f),
                new KeyFrame(0.74f, 1.48f),
                new KeyFrame(1.08f, 1.78f),
            ]),
            AlphaCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 1.0f),
                new KeyFrame(0.74f, 1.0f),
                new KeyFrame(1.08f, 0.0f),
            ]),
            ScaleCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 0.86f),
                new KeyFrame(0.09f, 1.52f),
                new KeyFrame(0.22f, 1.18f),
                new KeyFrame(1.08f, 0.96f),
            ]),
        });

        // Style 2: Player Hero Hurt — crimson -> deep scarlet gradient with leading '-' sign
        cfg.NumberStyles.Add(new HudNumberStyle
        {
            Mode = HudNumberMode.DigitAtlas,
            Prefix = 'j',
            PrefixGlyph = string.Empty,
            Gap = -5,
            Sign = true,
            Align = HudAlignment.Middle,
            Color = new Color(1.00f, 0.34f, 0.30f, 1.0f),
            BottomColor = new Color(0.72f, 0.06f, 0.08f, 1.0f),
            MoveCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 0.14f),
                new KeyFrame(0.26f, 0.72f),
                new KeyFrame(0.90f, 1.24f),
            ]),
            AlphaCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 1.0f),
                new KeyFrame(0.62f, 1.0f),
                new KeyFrame(0.90f, 0.0f),
            ]),
            ScaleCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 0.66f),
                new KeyFrame(0.09f, 0.98f),
                new KeyFrame(0.22f, 0.80f),
                new KeyFrame(0.90f, 0.70f),
            ]),
        });

        // Style 3: Heal / Lifesteal — bright jade -> forest green gradient with leading '+' sign
        cfg.NumberStyles.Add(new HudNumberStyle
        {
            Mode = HudNumberMode.DigitAtlas,
            Prefix = 'j',
            PrefixGlyph = string.Empty,
            Gap = -5,
            Sign = true,
            Align = HudAlignment.Middle,
            Color = new Color(0.46f, 1.00f, 0.56f, 1.0f),
            BottomColor = new Color(0.10f, 0.72f, 0.28f, 1.0f),
            MoveCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 0.18f),
                new KeyFrame(0.35f, 0.88f),
                new KeyFrame(0.95f, 1.42f),
            ]),
            AlphaCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 1.0f),
                new KeyFrame(0.66f, 1.0f),
                new KeyFrame(0.95f, 0.0f),
            ]),
            ScaleCurve = new RuntimeAnimationCurve(
            [
                new KeyFrame(0.00f, 0.68f),
                new KeyFrame(0.11f, 1.00f),
                new KeyFrame(0.95f, 0.80f),
            ]),
        });

        return cfg;
    }

    public static void ConfigureActorNameplate(Hud hud, SanguoFieldActor actor, bool isActiveLeader)
    {
        bool isPlayer = actor.Camp == SanguoBattleStage.PlayerCamp;
        bool isBoss = actor.ID == SanguoBossController.LvBuActorId;

        HudRelation relation = isPlayer
            ? (isActiveLeader ? HudRelation.Self : HudRelation.Team)
            : (isBoss ? HudRelation.Friend : HudRelation.Enemy);

        hud.SetBloodVisible(true, relation);

        if (isBoss)
        {
            hud.SetText(HudSlot.Name, "温侯 · 吕布", relation);
            hud.SetTextStyle(HudSlot.Name,
                new Color(1.00f, 0.90f, 0.42f, 1.0f),
                new Color(0.12f, 0.03f, 0.02f, 1.0f),
                outlineWidth: 2.6f,
                fontSize: 25);
            hud.SetIcon(HudSlot.GuildIcon, "Point_Enemy_General", relation);
        }
        else if (isPlayer)
        {
            string title = SanguoBattleHudController.LocalizedHeroName(actor.Name);
            hud.SetText(HudSlot.Name, title, relation);
            hud.SetTextStyle(HudSlot.Name,
                isActiveLeader ? new Color(0.96f, 1.00f, 0.88f, 1.0f) : new Color(0.84f, 0.94f, 1.00f, 1.0f),
                new Color(0.04f, 0.06f, 0.08f, 1.0f),
                outlineWidth: 2.2f,
                fontSize: isActiveLeader ? 23 : 20);
            hud.SetSlotVisible(HudSlot.GuildIcon, false);
        }
        else
        {
            hud.SetSlotVisible(HudSlot.Name, false);
            hud.SetSlotVisible(HudSlot.GuildIcon, false);
        }
    }

    public void PopDamageNumber(SanguoFieldActor actor, Float3 worldAnchor, int damage, bool isCrit)
    {
        if (_manager == null || damage <= 0) return;

        bool isPlayerHurt = actor.Camp == SanguoBattleStage.PlayerCamp;
        int styleIndex = isPlayerHurt
            ? StyleHeroHurt
            : (isCrit ? StyleCritHit : StyleNormalHit);
        int signedValue = isPlayerHurt ? -damage : damage;

        Vec2 scatter = ScatterPattern[_scatterIndex++ & (ScatterPattern.Length - 1)];
        Float3 camOffset = new(scatter.X, scatter.Y + (isCrit ? 0.18f : 0f), 0f);
        _manager.PopWorldNumber(styleIndex, signedValue, worldAnchor, camOffset);
    }

    public void PopHealNumber(Float3 worldAnchor, int amount)
    {
        if (_manager == null || amount <= 0) return;
        Vec2 scatter = ScatterPattern[_scatterIndex++ & (ScatterPattern.Length - 1)];
        _manager.PopWorldNumber(StyleHeal, amount, worldAnchor, new Float3(scatter.X * 0.5f, scatter.Y + 0.12f, 0f));
    }

    /// <summary>
    /// Updates the pooled overhead blood bars for nearby and recently damaged GPU-crowd soldiers.
    /// Runs allocation-free in O(N * K) with fixed-size scratch arrays.
    /// </summary>
    public void SyncCrowdBloodBars(
        IReadOnlyList<SanguoFieldActor> enemies,
        SanguoFieldActor? leader,
        Func<SanguoFieldActor, Float3> resolveWorldPos,
        Func<SanguoFieldActor, float> resolveBarHeight)
    {
        if (_manager == null || leader == null) return;

        int pickedCount = 0;
        float maxDistSq = CrowdBarMaxRange * CrowdBarMaxRange;
        SanGuoXEngine.Battle.Float2 leaderPos = leader.Position;

        for (int i = 0; i < enemies.Count; i++)
        {
            SanguoFieldActor enemy = enemies[i];
            if (enemy.Dead || enemy.ID == SanguoBossController.LvBuActorId) continue;

            float dx = enemy.Position.X - leaderPos.X;
            float dy = enemy.Position.Y - leaderPos.Y;
            float distSq = dx * dx + dy * dy;
            if (distSq > maxDistSq) continue;

            // Prioritize damaged enemies so every hit target shows its dropping HP bar immediately.
            bool damaged = enemy.Health.Hp < enemy.Health.MaxHp;
            float score = distSq - (damaged ? 260f : 0f);

            if (pickedCount < MaxCrowdBloodBars)
            {
                _candidateActors[pickedCount] = enemy;
                _candidateScores[pickedCount] = score;
                pickedCount++;
            }
            else
            {
                int worstIdx = 0;
                float worstScore = _candidateScores[0];
                for (int k = 1; k < MaxCrowdBloodBars; k++)
                {
                    if (_candidateScores[k] > worstScore)
                    {
                        worstScore = _candidateScores[k];
                        worstIdx = k;
                    }
                }
                if (score < worstScore)
                {
                    _candidateActors[worstIdx] = enemy;
                    _candidateScores[worstIdx] = score;
                }
            }
        }

        for (int s = 0; s < MaxCrowdBloodBars; s++)
        {
            CrowdBarSlot slot = _crowdSlots[s];
            if (s < pickedCount && _candidateActors[s] is SanguoFieldActor actor)
            {
                Float3 basePos = resolveWorldPos(actor);
                float h = resolveBarHeight(actor);
                Float3 anchor = new(basePos.X, basePos.Y + h, basePos.Z);
                float pct = actor.Health.Hp / (float)Math.Max(1, actor.Health.MaxHp);

                if (slot.Hud == null)
                {
                    slot.Hud = _manager.CreateHud(++_nextCrowdHudId).InitAtPosition(anchor, Float3.Zero);
                    slot.Hud.SetBloodVisible(true, HudRelation.Enemy);
                    slot.Visible = true;
                    slot.LastPercent = -1f;
                }
                else
                {
                    slot.Hud.SetWorldPosition(anchor);
                    if (!slot.Visible)
                    {
                        slot.Hud.SetBloodVisible(true, HudRelation.Enemy);
                        slot.Visible = true;
                    }
                }

                if (!ReferenceEquals(slot.Actor, actor) || MathF.Abs(slot.LastPercent - pct) > 0.0005f)
                {
                    slot.Hud.SetBloodPercent(pct);
                    slot.Actor = actor;
                    slot.LastPercent = pct;
                }
            }
            else if (slot.Hud != null && slot.Visible)
            {
                slot.Hud.SetSlotVisible(HudSlot.Blood, false);
                slot.Visible = false;
                slot.Actor = null;
            }
        }

        ActiveCrowdBarCount = pickedCount;
    }

    public void Reset()
    {
        for (int i = 0; i < _crowdSlots.Length; i++)
        {
            if (_crowdSlots[i]?.Hud != null)
                _crowdSlots[i].Hud!.Release();
            _crowdSlots[i] = new CrowdBarSlot();
        }
        ActiveCrowdBarCount = 0;
        _manager = null;
    }

    private HudSpriteTable BuildSpriteTable(out int spriteCount, out int glyphCount)
    {
        HudSpriteTable table = HudSpriteTable.CreateBundled();
        int loadedSprites = 0;
        spriteCount = 0;
        glyphCount = 0;

        string? manifestPath = FindManifestPath();
        if (string.IsNullOrEmpty(manifestPath) || !File.Exists(manifestPath))
            return table;

        SanguoHudMeshManifest? manifest = JsonSerializer.Deserialize<SanguoHudMeshManifest>(File.ReadAllText(manifestPath));
        if (manifest == null)
            return table;

        string projectRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(manifestPath)!, "..", "..", ".."));

        Texture2D? LoadManifestSprite(string key)
        {
            if (_loadedTextures.TryGetValue(key, out Texture2D? cached))
                return cached;
            if (!manifest.Sprites.TryGetValue(key, out SanguoHudMeshSpriteEntry? entry))
                return null;

            Texture2D? tex = null;
            if (!string.IsNullOrEmpty(entry.Guid) && Guid.TryParse(entry.Guid, out Guid assetGuid))
            {
                var assetRef = new AssetRef<Texture2D>(assetGuid);
                assetRef.EnsureLoaded();
                tex = assetRef.Res;
            }
            if (tex == null && !string.IsNullOrEmpty(entry.Path))
            {
                string abs = Path.Combine(projectRoot, entry.Path.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(abs))
                    tex = Texture2D.FromFile(abs, generateMipmaps: true, srgbSampling: false);
            }
            if (tex != null)
                _loadedTextures[key] = tex;
            return tex;
        }

        void RegisterSliced(string spriteName, string manifestKey, Float4 border)
        {
            Texture2D? tex = LoadManifestSprite(manifestKey);
            if (tex == null) return;
            HudSpriteInfo info = table.Register(spriteName, tex);
            info.Border = border;
            loadedSprites++;
        }

        // Authentic jws2 overhead blood bar frame & per-relation gradient fill strips
        RegisterSliced("Blood_bg", "Battle_HpBg_General", new Float4(6f, 4f, 6f, 4f));
        RegisterSliced("Battle_HpBg_General", "Battle_HpBg_General", new Float4(6f, 4f, 6f, 4f));
        RegisterSliced("Battle_NormalBg_Small", "Battle_NormalBg_Small", new Float4(4f, 4f, 4f, 4f));
        RegisterSliced("_Fill_1", "Battle_Strip_Green_Small", new Float4(2f, 2f, 2f, 2f));  // Self (active leader)
        RegisterSliced("_Fill_2", "Battle_Strip_Blue_Small", new Float4(2f, 2f, 2f, 2f));   // Team (companions)
        RegisterSliced("_Fill_3", "Battle_Strip_Orange_Small", new Float4(2f, 2f, 2f, 2f)); // Friend slot -> Boss LvBu
        RegisterSliced("_Fill_4", "Battle_Strip_Red_Small", new Float4(2f, 2f, 2f, 2f));    // Enemy (Yellow Turban crowd)
        RegisterSliced("Battle_ArmorFg_General", "Battle_ArmorFg_General", new Float4(1f, 2f, 1f, 2f));
        RegisterSliced("Point_Enemy_General", "Point_Enemy_General", Float4.Zero);

        // Authentic jws2 calligraphic hurt-number atlas (20 glyphs on 1 GPU texture)
        Texture2D? hurtAtlas = LoadManifestSprite(manifest.HurtFontAtlasSprite);
        if (hurtAtlas != null && !string.IsNullOrEmpty(manifest.HurtFontIndex))
        {
            glyphCount = table.RegisterAtlas(hurtAtlas, manifest.HurtFontIndex);
            loadedSprites += glyphCount;
        }

        spriteCount = loadedSprites;
        return table;
    }

    public static string? FindManifestPath()
    {
        const string rel = "Assets/Data/TaoYuan/SanguoHudMeshManifest.json";
        string[] roots =
        [
            Environment.CurrentDirectory,
            AppContext.BaseDirectory,
            Path.Combine(Environment.CurrentDirectory, "SanGuoXEngine"),
        ];
        for (int i = 0; i < roots.Length; i++)
        {
            string? dir = roots[i];
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, rel.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(candidate))
                    return candidate;
                string subCandidate = Path.Combine(dir, "SanGuoXEngine", rel.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(subCandidate))
                    return subCandidate;
                dir = Directory.GetParent(dir)?.FullName;
            }
        }
        return null;
    }
}
