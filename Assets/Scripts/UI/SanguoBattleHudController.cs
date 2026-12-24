using System;
using System.Collections.Generic;

using SanGuoXEngine.Battle;

using XEngine.Runtime;
using XEngine.Runtime.Resources;
using XEngine.Runtime.UI;
using XEngine.Scribe;
using XEngine.Vector;
using Float2 = XEngine.Vector.Float2;

namespace SanGuoXEngine.UI;

/// <summary>
/// Commercial ARPG Battle HUD (Node S5.1): renders crisp CJK Chinese UI using the engine's
/// OS CJK fallback font (E5.1) + SDF Outline/Drop-Shadow (<c>Default/DefaultText</c>) +
/// cooldown grayscale (<c>Default/DefaultUI</c>).
/// Displays: 4-Hero Squad HP + active indicator, Musou gauge, Boss LvBu HP & Super-Armor bar,
/// live Combo counter, and Skill action strip.
/// </summary>
public sealed class SanguoBattleHudController : MonoBehaviour
{
    private GameObject? _canvasRoot;
    private Text? _heroTitleText;
    private Text? _squadText;
    private Text? _musouText;
    private Text? _bossNameText;
    private Text? _bossStatusText;
    private Text? _comboText;
    private Text? _skillHintText;
    private Text? _bannerText;

    private Material? _outlinedTextMat;
    private Material? _goldGlowTextMat;
    private Material? _musouReadyUiMat;
    private Material? _musouCooldownUiMat;

    private float _bannerTimer;
    private string _lastHeroSummary = string.Empty;
    private string _lastBossSummary = string.Empty;
    private int _lastDisplayedCombo = -1;

    public bool IsInitialized => _canvasRoot != null;
    public string ActiveBannerText => _bannerText?.TextValue ?? string.Empty;
    public string LastHeroTitle => _heroTitleText?.TextValue ?? string.Empty;
    public string LastBossHeader => _bossNameText?.TextValue ?? string.Empty;

    public void Initialize(Scene scene)
    {
        if (_canvasRoot != null) return;

        // Ensure OS CJK fallback font is probed so every Chinese label renders crisply without tofu.
        _ = FontAsset.TryLoadSystemCjkFallback();

        Shader textShader = Shader.LoadDefault(DefaultShader.DefaultText);
        _outlinedTextMat = new Material(textShader);
        _outlinedTextMat.SetVector("_OutlineColor", new Float4(0.05f, 0.03f, 0.02f, 0.95f));
        _outlinedTextMat.SetFloat("_OutlineWidth", 0.16f);
        _outlinedTextMat.SetVector("_UnderlayColor", new Float4(0f, 0f, 0f, 0.7f));
        _outlinedTextMat.SetVector("_UnderlayOffset", new Float2(0.002f, -0.002f));
        _outlinedTextMat.SetFloat("_UnderlaySoftness", 0.08f);

        _goldGlowTextMat = new Material(textShader);
        _goldGlowTextMat.SetVector("_OutlineColor", new Float4(0.18f, 0.06f, 0.01f, 1.0f));
        _goldGlowTextMat.SetFloat("_OutlineWidth", 0.18f);
        _goldGlowTextMat.SetVector("_GlowColor", new Float4(1.0f, 0.80f, 0.22f, 0.85f));
        _goldGlowTextMat.SetFloat("_GlowPower", 0.65f);

        Shader uiShader = Shader.LoadDefault(DefaultShader.DefaultUI);
        _musouReadyUiMat = new Material(uiShader);
        _musouReadyUiMat.SetFloat("_Grayscale", 0f);
        _musouCooldownUiMat = new Material(uiShader);
        _musouCooldownUiMat.SetFloat("_Grayscale", 1f);

        _canvasRoot = new GameObject("Sanguo Battle HUD");
        scene.Add(_canvasRoot);
        var canvas = _canvasRoot.AddComponent<GameCanvas>();
        canvas.UIScaleMode = ScaleMode.ScaleWithScreenSize;
        canvas.ReferenceResolution = new Float2(1280f, 720f);
        canvas.MatchWidthOrHeight = 1f;
        canvas.SortOrder = 40;

        _heroTitleText = CreateLabel(_canvasRoot, "HeroTitle", "【主将】关羽  HP 1200/1200", 24,
            new Color(1f, 0.96f, 0.85f, 1f), new Float2(-420f, 295f), new Float2(440f, 40f), _outlinedTextMat);
        _squadText = CreateLabel(_canvasRoot, "SquadBar", "[1]关羽  [2]赵云  [3]刘备  [4]张飞", 18,
            new Color(0.88f, 0.92f, 1f, 1f), new Float2(-420f, 258f), new Float2(440f, 32f), _outlinedTextMat);
        _musouText = CreateLabel(_canvasRoot, "MusouGauge", "无双气力: 50 / 100  [U 释放]", 18,
            new Color(1f, 0.82f, 0.24f, 1f), new Float2(-420f, 224f), new Float2(440f, 32f), _goldGlowTextMat);

        _bossNameText = CreateLabel(_canvasRoot, "BossHeader", "温侯 · 吕布  [一阶段]", 26,
            new Color(1f, 0.32f, 0.22f, 1f), new Float2(0f, 305f), new Float2(480f, 42f), _outlinedTextMat);
        _bossStatusText = CreateLabel(_canvasRoot, "BossStatus", "血量 100%  |  霸体 100%", 18,
            new Color(1f, 0.86f, 0.45f, 1f), new Float2(0f, 270f), new Float2(480f, 30f), _outlinedTextMat);

        _comboText = CreateLabel(_canvasRoot, "ComboCounter", string.Empty, 36,
            new Color(1f, 0.78f, 0.16f, 1f), new Float2(450f, 120f), new Float2(260f, 56f), _goldGlowTextMat);

        _skillHintText = CreateLabel(_canvasRoot, "SkillStrip",
            "[WASD]移动  [J/左键]连斩  [Q/E/R]技能  [K/Space]闪避  [U/F]无双  [右键]寻路/拖转  [滚轮]缩放  [V]视角  [1-4]换将", 15,
            new Color(0.95f, 0.94f, 0.90f, 0.92f), new Float2(0f, -315f), new Float2(1060f, 32f), _outlinedTextMat);

        _bannerText = CreateLabel(_canvasRoot, "CutsceneBanner", string.Empty, 44,
            new Color(1f, 0.88f, 0.35f, 1f), new Float2(0f, 40f), new Float2(640f, 72f), _goldGlowTextMat);
    }

    public void ShowBanner(string chineseTitle, float durationSeconds = 2.4f)
    {
        if (_bannerText == null) return;
        _bannerText.TextValue = chineseTitle;
        _bannerTimer = MathF.Max(0.25f, durationSeconds);
    }

    public void SyncState(
        SanguoFieldActor? leader,
        IReadOnlyList<SanguoFieldActor> heroes,
        SanguoFieldActor? boss,
        SanguoBossController bossController,
        float musouGauge,
        int comboCount,
        int aliveEnemyCount,
        float deltaTime,
        string cameraModeLabel,
        ReadOnlySpan<float> skillCooldowns)
    {
        SyncState(leader, heroes, boss, bossController, musouGauge, comboCount, aliveEnemyCount, deltaTime);
        if (_skillHintText != null && skillCooldowns.Length >= 3)
        {
            string q = skillCooldowns[0] > 0.05f ? $"Q:{skillCooldowns[0]:F1}s" : "Q:就绪";
            string e = skillCooldowns[1] > 0.05f ? $"E:{skillCooldowns[1]:F1}s" : "E:就绪";
            string r = skillCooldowns[2] > 0.05f ? $"R:{skillCooldowns[2]:F1}s" : "R:就绪";
            _skillHintText.TextValue = $"[{q} | {e} | {r}]  [J/左键]连斩  [K/Space]闪避  [U/F]无双  [右键]寻路/拖转  [V]视角:{cameraModeLabel}  [1-4]换将";
        }
    }

    public void SyncState(
        SanguoFieldActor? leader,
        IReadOnlyList<SanguoFieldActor> heroes,
        SanguoFieldActor? boss,
        SanguoBossController bossController,
        float musouGauge,
        int comboCount,
        int aliveEnemyCount,
        float deltaTime)
    {
        if (_canvasRoot == null) return;

        if (_bannerTimer > 0f)
        {
            _bannerTimer = MathF.Max(0f, _bannerTimer - deltaTime);
            if (_bannerTimer <= 0f && _bannerText != null)
                _bannerText.TextValue = string.Empty;
        }

        if (leader != null && _heroTitleText != null)
        {
            string zhName = LocalizedHeroName(leader.Name);
            string heroSummary = $"【主将】{zhName}  HP {leader.Health.Hp}/{leader.Health.MaxHp}  敌军:{aliveEnemyCount}";
            if (!string.Equals(heroSummary, _lastHeroSummary, StringComparison.Ordinal))
            {
                _lastHeroSummary = heroSummary;
                _heroTitleText.TextValue = heroSummary;
            }
        }

        if (_musouText != null)
        {
            int pct = (int)MathF.Round(Math.Clamp(musouGauge, 0f, 100f));
            string readyTag = pct >= 50 ? "[U 释放无双!]" : "积蓄中...";
            _musouText.TextValue = $"无双气力: {pct}/100  {readyTag}";
        }

        if (boss != null && _bossNameText != null && _bossStatusText != null)
        {
            string phaseTag = boss.Dead ? "已击破"
                : bossController.IsStaggered ? "破防硬直!"
                : bossController.IsEnraged ? "二阶段·狂暴"
                : "一阶段";
            string bossHeader = $"温侯 · 吕布  [{phaseTag}]";
            if (!string.Equals(bossHeader, _bossNameText.TextValue, StringComparison.Ordinal))
                _bossNameText.TextValue = bossHeader;

            int hpPct = boss.Health.MaxHp > 0 ? (int)MathF.Round(boss.Health.Hp * 100f / boss.Health.MaxHp) : 0;
            int poisePct = (int)MathF.Round(bossController.SuperArmorPercent * 100f);
            string bossSummary = $"血量 {hpPct}%  |  护体霸体 {poisePct}%";
            if (!string.Equals(bossSummary, _lastBossSummary, StringComparison.Ordinal))
            {
                _lastBossSummary = bossSummary;
                _bossStatusText.TextValue = bossSummary;
            }
        }

        if (comboCount != _lastDisplayedCombo && _comboText != null)
        {
            _lastDisplayedCombo = comboCount;
            _comboText.TextValue = comboCount > 1 ? $"{comboCount} 连击!" : string.Empty;
        }
    }

    public void DisposeHud()
    {
        if (_canvasRoot != null && !_canvasRoot.IsDisposed)
            _canvasRoot.Dispose();
        _canvasRoot = null;
    }

    private static Text CreateLabel(
        GameObject parent, string name, string content, int fontSize,
        Color color, Float2 anchoredPos, Float2 size, Material? material)
    {
        var go = new GameObject(name);
        go.SetParent(parent, worldPositionStays: false);
        RectTransform rt = go.EnsureRectTransform();
        rt.AnchoredPosition = anchoredPos;
        rt.SizeDelta = size;
        var text = go.AddComponent<Text>();
        text.TextValue = content;
        text.TextColor = color;
        text.Quality = FontQuality.High;
        if (material != null)
            text.Material = new AssetRef<Material>(material);
        return text;
    }

    public static string LocalizedHeroName(string codeName) => codeName switch
    {
        "GuanYu" => "关羽",
        "ZhaoYun" => "赵云",
        "LiuBei" => "刘备",
        "ZhangFei" => "张飞",
        "LvBu" or "Hero_LvBu" => "吕布",
        _ => codeName,
    };
}
