using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

using SanGuoXEngine.Battle;

using XEngine.Runtime;
using XEngine.Runtime.Resources;
using XEngine.Runtime.UI;
using XEngine.Scribe;
using XEngine.Vector;
using Float2 = XEngine.Vector.Float2;
using TAlignment = XEngine.Runtime.UI.TextAlignment;

namespace SanGuoXEngine.UI;

/// <summary>
/// Always-visible mobile/desktop ARPG virtual joystick wired directly into the battle HUD.
/// Dragging the ring/knob emits normalized <see cref="Value"/> (+Y up = forward); pressing
/// keyboard WASD also deflects the thumb knob visually via <see cref="SetVisualOffset"/>.
/// </summary>
public sealed class SanguoVirtualJoystick : UIBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public float DeadZone = 0.10f;
    public float MaxRadius = 46f;
    public RectTransform? ThumbRect;

    public Float2 Value { get; private set; }
    public bool IsDragging { get; private set; }

    public override bool IsRaycastCandidate => true;
    public override void GenerateMesh(UIMeshBuilder builder, in UIContext context) { }

    private Float2 _centerDesign;

    public void OnPointerDown(PointerEventData e)
    {
        IsDragging = true;
        Rect r = RectTransform.ComputedRect;
        _centerDesign = new Float2((r.Min.X + r.Max.X) * 0.5f, (r.Min.Y + r.Max.Y) * 0.5f);
        UpdateFromPointer(e.DesignPosition);
        e.Use();
    }

    public void OnDrag(PointerEventData e)
    {
        if (!IsDragging) return;
        UpdateFromPointer(e.DesignPosition);
        e.Use();
    }

    public void OnPointerUp(PointerEventData e)
    {
        IsDragging = false;
        Value = Float2.Zero;
        if (ThumbRect != null) ThumbRect.AnchoredPosition = Float2.Zero;
        e.Use();
    }

    /// <summary>Deflects the thumb visually from WASD keyboard input when not actively dragged.</summary>
    public void SetVisualOffset(Float2 normalizedMove)
    {
        if (IsDragging || ThumbRect == null) return;
        float len = Float2.Length(normalizedMove);
        Float2 clamped = len > 1f ? normalizedMove * (1f / len) : normalizedMove;
        ThumbRect.AnchoredPosition = clamped * MaxRadius;
    }

    private void UpdateFromPointer(Float2 designPos)
    {
        Float2 offset = designPos - _centerDesign;
        float len = Float2.Length(offset);
        float maxR = MathF.Max(16f, MaxRadius);
        Float2 norm = len > maxR ? offset * (1f / len) : offset * (1f / maxR);
        Value = Float2.Length(norm) < DeadZone ? Float2.Zero : norm;
        if (ThumbRect != null)
        {
            Float2 clamped = len > maxR ? offset * (maxR / len) : offset;
            ThumbRect.AnchoredPosition = clamped;
        }
    }

    /// <summary>Pure helper used by unit tests to verify clamping and deadzone math.</summary>
    public static Float2 ClampStick(Float2 offsetPx, float maxRadius, float deadZone)
    {
        float len = Float2.Length(offsetPx);
        float r = MathF.Max(1f, maxRadius);
        Float2 norm = len > r ? offsetPx * (1f / len) : offsetPx * (1f / r);
        return Float2.Length(norm) < deadZone ? Float2.Zero : norm;
    }
}

internal sealed class BattleUiSpriteEntry
{
    [JsonPropertyName("guid")] public string Guid { get; set; } = string.Empty;
    [JsonPropertyName("path")] public string Path { get; set; } = string.Empty;
}

/// <summary>
/// Commercial ARPG Battle HUD matching jws2 <c>UIInBattleView</c>, <c>UIBattleAttackPanel</c>,
/// <c>UIBattleBossBattleInfoView</c>, and <c>UIBattleCombo</c> at 1280×720 reference resolution:
/// - Bottom-left always-visible draggable virtual joystick (synced with WASD)
/// - Bottom-right fan-arc skill cluster: NormalAttack [J], 3 Hero Skills [Q/E/R] with Radial360
///   cooldown masks & dynamic hero icon swap, Dodge [K], glowing ornate Musou [U], Camera mode [V]
/// - Top-left hero portrait frame, HP bar, Musou bar, enemy counter, 4-hero clickable switch row
/// - Top-center Boss LvBu portrait, HP bar, Super-Armor/Poise bar, phase badge
/// - Right combo brushstroke badge + cutscene banner
/// Uses authentic ported jws2 sprites under <c>Assets/UI/</c> + OS CJK fallback font.
/// </summary>
public sealed class SanguoBattleHudController : MonoBehaviour
{
    private static readonly string[] SquadOrder = ["GuanYu", "ZhaoYun", "LiuBei", "ZhangFei"];

    public event Action? AttackClicked;
    public event Action<int>? SkillSlotClicked;
    public event Action? DodgeClicked;
    public event Action? MusouClicked;
    public event Action<int>? SwitchHeroClicked;
    public event Action? ToggleCameraClicked;

    private readonly Dictionary<string, Sprite> _sprites = new(StringComparer.OrdinalIgnoreCase);

    private GameObject? _canvasRoot;
    private GameObject? _eventSystemGo;
    private SanguoVirtualJoystick? _joystick;

    // Top-left hero & squad
    private Image? _leaderPortrait;
    private Text? _heroTitleText;
    private Image? _heroHpFill;
    private Image? _heroMusouFill;
    private Text? _musouStatusText;
    private readonly Image?[] _squadHighlights = new Image?[4];

    // Top-center Boss
    private Text? _bossNameText;
    private Text? _bossStatusText;
    private Image? _bossHpFill;
    private Image? _bossPoiseFill;

    // Bottom-right skill cluster
    private readonly Image?[] _skillIcons = new Image?[3];
    private readonly Image?[] _skillCdMasks = new Image?[3];
    private readonly Text?[] _skillCdTexts = new Text?[3];
    private Image? _musouIcon;
    private Image? _musouFrame;
    private Text? _musouBtnLabel;
    private Text? _cameraModeText;

    // Combo + Cutscene banner
    private GameObject? _comboGroup;
    private Text? _comboText;
    private Text? _bannerText;

    private Material? _outlinedTextMat;
    private Material? _goldGlowTextMat;
    private Material? _uiNormalMat;
    private Material? _uiGrayscaleMat;

    private float _bannerTimer;
    private string _lastHeroName = string.Empty;
    private string _lastHeroSummary = string.Empty;
    private string _lastBossSummary = string.Empty;
    private string _lastCameraLabel = string.Empty;
    private int _lastDisplayedCombo = -1;
    private bool _lastMusouReady;

    public bool IsInitialized => _canvasRoot != null;
    public int LoadedSpriteCount => _sprites.Count;
    public Float2 VirtualMoveInput => _joystick?.Value ?? Float2.Zero;
    public bool HasJoystick => _joystick != null;
    public int SkillButtonCount => 3;
    public string ActiveBannerText => _bannerText?.TextValue ?? string.Empty;
    public string LastHeroTitle => _heroTitleText?.TextValue ?? string.Empty;
    public string LastBossHeader => _bossNameText?.TextValue ?? string.Empty;

    public void Initialize(Scene scene)
    {
        if (_canvasRoot != null) return;

        _ = FontAsset.TryLoadSystemCjkFallback();
        LoadUiSprites();

        Shader textShader = Shader.LoadDefault(DefaultShader.DefaultText);
        _outlinedTextMat = new Material(textShader);
        _outlinedTextMat.SetVector("_OutlineColor", new Float4(0.03f, 0.02f, 0.01f, 1.0f));
        _outlinedTextMat.SetFloat("_OutlineWidth", 0.25f);
        _outlinedTextMat.SetVector("_UnderlayColor", new Float4(0f, 0f, 0f, 0.88f));
        _outlinedTextMat.SetVector("_UnderlayOffset", new Float2(0.003f, -0.003f));
        _outlinedTextMat.SetFloat("_UnderlaySoftness", 0.06f);

        _goldGlowTextMat = new Material(textShader);
        _goldGlowTextMat.SetVector("_OutlineColor", new Float4(0.18f, 0.06f, 0.01f, 1.0f));
        _goldGlowTextMat.SetFloat("_OutlineWidth", 0.18f);
        _goldGlowTextMat.SetVector("_GlowColor", new Float4(1.0f, 0.80f, 0.22f, 0.85f));
        _goldGlowTextMat.SetFloat("_GlowPower", 0.55f);

        Shader uiShader = Shader.LoadDefault(DefaultShader.DefaultUI);
        _uiNormalMat = new Material(uiShader);
        _uiNormalMat.SetFloat("_Grayscale", 0f);
        _uiGrayscaleMat = new Material(uiShader);
        _uiGrayscaleMat.SetFloat("_Grayscale", 1f);

        // Ensure an EventSystem + StandaloneInputModule exist so buttons & joystick receive clicks/drags.
        if (EventSystem.ForScene(scene) == null)
        {
            _eventSystemGo = new GameObject("Sanguo UI EventSystem");
            scene.Add(_eventSystemGo);
            var es = _eventSystemGo.AddComponent<EventSystem>();
            es.DragThreshold = 4f;
            _eventSystemGo.AddComponent<StandaloneInputModule>();
        }

        _canvasRoot = new GameObject("Sanguo Battle HUD");
        scene.Add(_canvasRoot);
        var canvas = _canvasRoot.AddComponent<GameCanvas>();
        canvas.UIScaleMode = ScaleMode.ScaleWithScreenSize;
        canvas.ReferenceResolution = new Float2(1280f, 720f);
        canvas.MatchWidthOrHeight = 1f;
        canvas.SortOrder = 40;
        _canvasRoot.AddComponent<GraphicRaycaster>();

        BuildTopLeftHeroHud(_canvasRoot);
        BuildTopCenterBossHud(_canvasRoot);
        BuildBottomLeftJoystick(_canvasRoot);
        BuildBottomRightSkillArc(_canvasRoot);
        BuildComboAndBanner(_canvasRoot);

        ApplyHeroIconSet("GuanYu");
    }

    private void BuildTopLeftHeroHud(GameObject root)
    {
        var anchor = CreateAnchor(root, "TopLeft_HeroHud", new Float2(0f, 1f), new Float2(0f, 1f), Float2.Zero);

        // Active Hero Circular Portrait Frame
        CreateImage(anchor, "LeaderPortraitBg", "zd_bg_tx01", new Float2(56f, -54f), new Float2(74f, 74f), Color.White, raycast: false);
        _leaderPortrait = CreateImage(anchor, "LeaderPortrait", "head_guanyu", new Float2(56f, -54f), new Float2(64f, 64f), Color.White, raycast: false);
        CreateImage(anchor, "LeaderPortraitFrame", "zd_bg_tx04", new Float2(59f, -54f), new Float2(88f, 80f), Color.White, raycast: false);

        // Name + HP + Enemy counter
        _heroTitleText = CreateLabel(anchor, "HeroTitle", "关羽  HP 1200/1200  敌军 0", 17,
            new Color(1f, 0.97f, 0.88f, 1f), new Float2(228f, -29f), new Float2(280f, 28f),
            _outlinedTextMat, TAlignment.CenterLeft);

        // HP Bar (green fill)
        CreateImage(anchor, "HeroHpBg", "zd_bg_xtdi", new Float2(204f, -52f), new Float2(214f, 16f), new Color(1f, 1f, 1f, 0.92f), raycast: false);
        _heroHpFill = CreateFilledBar(anchor, "HeroHpFill", "zd_bg_jd11", new Float2(204f, -52f), new Float2(204f, 10f), Color.White);

        // Musou Bar (golden fill)
        CreateImage(anchor, "HeroMusouBg", "zd_bg_xtdi", new Float2(204f, -72f), new Float2(214f, 12f), new Color(1f, 1f, 1f, 0.88f), raycast: false);
        _heroMusouFill = CreateFilledBar(anchor, "HeroMusouFill", "zd_bg_jd13", new Float2(204f, -72f), new Float2(204f, 7f), new Color(1f, 0.90f, 0.35f, 1f));
        _musouStatusText = CreateLabel(anchor, "MusouStatus", "无双 50%", 14,
            new Color(1f, 0.90f, 0.38f, 1f), new Float2(356f, -72f), new Float2(96f, 22f),
            _outlinedTextMat, TAlignment.CenterLeft);

        // 4-Hero Clickable Quick-Switch Row [1..4]
        for (int i = 0; i < SquadOrder.Length; i++)
        {
            int idx = i;
            string hero = SquadOrder[i];
            float x = 36f + i * 58f;
            float y = -118f;
            var btnGo = new GameObject($"SquadBtn_{hero}");
            btnGo.SetParent(anchor, worldPositionStays: false);
            var rt = btnGo.EnsureRectTransform();
            rt.AnchorMin = new Float2(0f, 1f);
            rt.AnchorMax = new Float2(0f, 1f);
            rt.AnchoredPosition = new Float2(x, y);
            rt.SizeDelta = new Float2(48f, 48f);

            var bg = btnGo.AddComponent<Image>();
            BindSprite(bg, "zd_bg_tx01");
            bg.Type = ImageType.Simple;
            bg.Color = Color.White;
            bg.RaycastTarget = true;

            var btn = btnGo.AddComponent<Button>();
            btn.OnClick += () => SwitchHeroClicked?.Invoke(idx);

            _squadHighlights[i] = CreateImage(btnGo, "ActiveRing", "zd_kuang_wsjn", Float2.Zero, new Float2(54f, 54f),
                i == 0 ? new Color(1f, 0.88f, 0.28f, 1f) : new Color(0.5f, 0.5f, 0.55f, 0.45f),
                anchorCenter: true, raycast: false);
            CreateImage(btnGo, "Head", $"head_{hero.ToLowerInvariant()}", Float2.Zero, new Float2(40f, 40f),
                Color.White, anchorCenter: true, raycast: false);
            CreateLabel(btnGo, "KeyBadge", $"{i + 1}", 11,
                new Color(1f, 0.96f, 0.72f, 1f), new Float2(-15f, 16f), new Float2(16f, 16f),
                _outlinedTextMat, TAlignment.CenterMiddle, anchorCenter: true);
        }
    }

    private void BuildTopCenterBossHud(GameObject root)
    {
        var anchor = CreateAnchor(root, "TopCenter_BossHud", new Float2(0.5f, 1f), new Float2(0.5f, 1f), Float2.Zero);

        // LvBu diamond portrait
        CreateImage(anchor, "BossPortraitBg", "zd_bg_tx03", new Float2(-216f, -48f), new Float2(64f, 64f), Color.White, raycast: false, anchorCenter: true);
        CreateImage(anchor, "BossPortrait", "head_lvbu", new Float2(-216f, -48f), new Float2(46f, 46f), Color.White, raycast: false, anchorCenter: true);

        _bossNameText = CreateLabel(anchor, "BossHeader", "温侯 · 吕布  [一阶段]", 19,
            new Color(1f, 0.44f, 0.30f, 1f), new Float2(-10f, -25f), new Float2(260f, 28f),
            _outlinedTextMat, TAlignment.CenterLeft, anchorCenter: true);

        // Boss HP bar (orange-crimson fill)
        CreateImage(anchor, "BossHpBg", "zd_bg_jd03", new Float2(8f, -49f), new Float2(386f, 20f), Color.White, raycast: false, anchorCenter: true);
        _bossHpFill = CreateFilledBar(anchor, "BossHpFill", "zd_bg_jd12", new Float2(8f, -49f), new Float2(376f, 13f),
            new Color(1f, 0.30f, 0.18f, 1f), anchorCenter: true);

        // Boss Super-Armor / Poise bar (gold fill)
        CreateImage(anchor, "BossPoiseBg", "zd_bg_jd03", new Float2(8f, -66f), new Float2(386f, 9f), new Color(0.8f, 0.8f, 0.8f, 0.9f), raycast: false, anchorCenter: true);
        _bossPoiseFill = CreateFilledBar(anchor, "BossPoiseFill", "zd_bg_jd13", new Float2(8f, -66f), new Float2(376f, 5f),
            new Color(1f, 0.84f, 0.24f, 1f), anchorCenter: true);

        _bossStatusText = CreateLabel(anchor, "BossStatus", "HP 100%  霸体 100%", 14,
            new Color(1f, 0.94f, 0.72f, 1f), new Float2(138f, -25f), new Float2(180f, 22f),
            _outlinedTextMat, TAlignment.CenterRight, anchorCenter: true);
    }

    private void BuildBottomLeftJoystick(GameObject root)
    {
        var zone = new GameObject("BottomLeft_Joystick");
        zone.SetParent(root, worldPositionStays: false);
        var zrt = zone.EnsureRectTransform();
        zrt.AnchorMin = new Float2(0f, 0f);
        zrt.AnchorMax = new Float2(0f, 0f);
        zrt.Pivot = new Float2(0.5f, 0.5f);
        zrt.AnchoredPosition = new Float2(122f, 122f);
        zrt.SizeDelta = new Float2(184f, 184f);

        CreateImage(zone, "JoystickDial", "HomeRockerBg01", Float2.Zero, new Float2(146f, 146f),
            new Color(1f, 1f, 1f, 0.55f), anchorCenter: true, raycast: false);
        CreateImage(zone, "JoystickRing", "zd_btn_jnygd", Float2.Zero, new Float2(166f, 166f),
            new Color(1f, 1f, 1f, 0.92f), anchorCenter: true, raycast: false);

        var thumbImg = CreateImage(zone, "JoystickThumb", "zd_btn_jnyg", Float2.Zero, new Float2(68f, 68f),
            new Color(1f, 1f, 1f, 0.96f), anchorCenter: true, raycast: false);

        _joystick = zone.AddComponent<SanguoVirtualJoystick>();
        _joystick.ThumbRect = thumbImg.GameObject.RectTransform;
        _joystick.MaxRadius = 46f;
        _joystick.DeadZone = 0.10f;

        CreateLabel(zone, "JoystickHint", "移动 [WASD]", 14,
            new Color(1f, 0.98f, 0.90f, 0.95f), new Float2(0f, -96f), new Float2(120f, 22f),
            _outlinedTextMat, TAlignment.CenterMiddle, anchorCenter: true);
    }

    private void BuildBottomRightSkillArc(GameObject root)
    {
        var anchor = CreateAnchor(root, "BottomRight_SkillArc", new Float2(1f, 0f), new Float2(1f, 0f), Float2.Zero);

        // Subtle curved backing ring mirroring UIBattleAttackPanel zd_bg_38
        CreateImage(anchor, "SkillArcBg", "zd_bg_38", new Float2(-136f, 134f), new Float2(290f, 276f),
            new Color(1f, 1f, 1f, 0.42f), anchorCenter: true, raycast: false);

        // Primary Normal Attack Button [J]
        CreateActionButton(anchor, "Btn_Attack", "zd_bg_05", "zd_icon_pg", "J",
            new Float2(-114f, 108f), 108f, 76f, () => AttackClicked?.Invoke(), out _, out _, out _);

        // 3 Hero Skill Buttons in fan arc [Q / E / R]
        (Float2 Pos, string Key)[] skillSlots =
        [
            (new Float2(-240f, 76f),  "Q"),
            (new Float2(-228f, 174f), "E"),
            (new Float2(-150f, 238f), "R"),
        ];
        for (int i = 0; i < 3; i++)
        {
            int slot = i;
            CreateActionButton(anchor, $"Btn_Skill{i + 1}", "zd_bg_05", "SkillIcon_GuanYu_Skill1", skillSlots[i].Key,
                skillSlots[i].Pos, 74f, 58f, () => SkillSlotClicked?.Invoke(slot),
                out _skillIcons[i], out _skillCdMasks[i], out _skillCdTexts[i]);
        }

        // Dodge Button [K]
        CreateActionButton(anchor, "Btn_Dodge", "zd_bg_05_1", "zd_icon_sb", "K",
            new Float2(-318f, 64f), 64f, 44f, () => DodgeClicked?.Invoke(), out _, out _, out _);

        // Musou Ultimate Button [U] with ornate dragon ring
        var musouGo = new GameObject("Btn_Musou");
        musouGo.SetParent(anchor, worldPositionStays: false);
        var mrt = musouGo.EnsureRectTransform();
        mrt.AnchorMin = new Float2(0.5f, 0.5f);
        mrt.AnchorMax = new Float2(0.5f, 0.5f);
        mrt.AnchoredPosition = new Float2(-60f, 246f);
        mrt.SizeDelta = new Float2(92f, 92f);

        var musouBase = musouGo.AddComponent<Image>();
        BindSprite(musouBase, "zd_bg_05");
        musouBase.Type = ImageType.Simple;
        musouBase.Color = Color.White;
        musouBase.RaycastTarget = true;

        var musouBtn = musouGo.AddComponent<Button>();
        musouBtn.OnClick += () => MusouClicked?.Invoke();

        _musouIcon = CreateImage(musouGo, "MusouIcon", "SkillIcon_GuanYu_Musou", Float2.Zero, new Float2(66f, 66f),
            Color.White, anchorCenter: true, raycast: false);
        _musouFrame = CreateImage(musouGo, "MusouDragonFrame", "zd_kuang_wsjn", Float2.Zero, new Float2(98f, 98f),
            new Color(1f, 0.88f, 0.30f, 1f), anchorCenter: true, raycast: false);
        _musouBtnLabel = CreateLabel(musouGo, "MusouBadge", "U 无双", 13,
            new Color(1f, 0.88f, 0.32f, 1f), new Float2(0f, -44f), new Float2(72f, 20f),
            _goldGlowTextMat, TAlignment.CenterMiddle, anchorCenter: true);

        // Camera Free/Limit Toggle Button [V]
        var camGo = new GameObject("Btn_CameraMode");
        camGo.SetParent(anchor, worldPositionStays: false);
        var crt = camGo.EnsureRectTransform();
        crt.AnchorMin = new Float2(0.5f, 0.5f);
        crt.AnchorMax = new Float2(0.5f, 0.5f);
        crt.AnchoredPosition = new Float2(-42f, 146f);
        crt.SizeDelta = new Float2(48f, 48f);

        var camBase = camGo.AddComponent<Image>();
        BindSprite(camBase, "zd_bg_05_1");
        camBase.Type = ImageType.Simple;
        camBase.Color = new Color(1f, 1f, 1f, 0.85f);
        camBase.RaycastTarget = true;

        var camBtn = camGo.AddComponent<Button>();
        camBtn.OnClick += () => ToggleCameraClicked?.Invoke();

        CreateImage(camGo, "CamIcon", "Battle_Camera_Target", Float2.Zero, new Float2(30f, 30f),
            Color.White, anchorCenter: true, raycast: false);
        _cameraModeText = CreateLabel(camGo, "CamModeLabel", "自由[V]", 13,
            new Color(1f, 0.98f, 0.92f, 1f), new Float2(0f, -31f), new Float2(72f, 20f),
            _outlinedTextMat, TAlignment.CenterMiddle, anchorCenter: true);
    }

    private void BuildComboAndBanner(GameObject root)
    {
        _comboGroup = CreateAnchor(root, "ComboGroup", new Float2(1f, 0.5f), new Float2(1f, 0.5f), new Float2(-118f, 94f));
        CreateImage(_comboGroup, "ComboBg", "zd_msz_zhan", Float2.Zero, new Float2(174f, 102f),
            new Color(1f, 1f, 1f, 0.95f), anchorCenter: true, raycast: false);
        _comboText = CreateLabel(_comboGroup, "ComboCounter", string.Empty, 38,
            new Color(1f, 0.88f, 0.24f, 1f), new Float2(-52f, 4f), new Float2(110f, 52f),
            _goldGlowTextMat, TAlignment.CenterRight, anchorCenter: true);
        _comboGroup.Enabled = false;

        _bannerText = CreateLabel(root, "CutsceneBanner", string.Empty, 38,
            new Color(1f, 0.88f, 0.35f, 1f), new Float2(0f, 118f), new Float2(680f, 64f),
            _goldGlowTextMat, TAlignment.CenterMiddle, anchorCenter: true);
    }

    public void SetJoystickVisual(Float2 moveInput)
        => _joystick?.SetVisualOffset(moveInput);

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

        if (_cameraModeText != null && !string.Equals(cameraModeLabel, _lastCameraLabel, StringComparison.Ordinal))
        {
            _lastCameraLabel = cameraModeLabel;
            _cameraModeText.TextValue = $"{cameraModeLabel}[V]";
        }

        for (int i = 0; i < 3 && i < skillCooldowns.Length; i++)
        {
            float cd = MathF.Max(0f, skillCooldowns[i]);
            float maxCd = i == 0 ? 5f : (i == 1 ? 8f : 12f);
            float fill = cd > 0.05f ? Math.Clamp(cd / maxCd, 0f, 1f) : 0f;
            if (_skillCdMasks[i] is Image mask)
            {
                mask.FillAmount = fill;
                mask.GameObject.Enabled = fill > 0.01f;
            }
            if (_skillCdTexts[i] is Text cdText)
                cdText.TextValue = cd > 0.05f ? $"{cd:F1}" : string.Empty;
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

        if (leader != null)
        {
            if (!string.Equals(leader.Name, _lastHeroName, StringComparison.Ordinal))
            {
                _lastHeroName = leader.Name;
                ApplyHeroIconSet(leader.Name);
                for (int i = 0; i < SquadOrder.Length; i++)
                {
                    if (_squadHighlights[i] is Image ring)
                        ring.Color = string.Equals(SquadOrder[i], leader.Name, StringComparison.OrdinalIgnoreCase)
                            ? new Color(1f, 0.88f, 0.28f, 1f)
                            : new Color(0.55f, 0.55f, 0.60f, 0.40f);
                }
            }

            if (_heroTitleText != null)
            {
                string zhName = LocalizedHeroName(leader.Name);
                string heroSummary = $"{zhName}  HP {leader.Health.Hp}/{leader.Health.MaxHp}  敌军 {aliveEnemyCount}";
                if (!string.Equals(heroSummary, _lastHeroSummary, StringComparison.Ordinal))
                {
                    _lastHeroSummary = heroSummary;
                    _heroTitleText.TextValue = heroSummary;
                }
            }

            if (_heroHpFill != null)
                _heroHpFill.FillAmount = leader.Health.MaxHp > 0 ? Math.Clamp(leader.Health.Hp / (float)leader.Health.MaxHp, 0f, 1f) : 0f;
        }

        float musou01 = Math.Clamp(musouGauge / 100f, 0f, 1f);
        int pct = (int)MathF.Round(musou01 * 100f);
        bool musouReady = pct >= 50;
        if (_heroMusouFill != null) _heroMusouFill.FillAmount = musou01;
        if (_musouStatusText != null) _musouStatusText.TextValue = musouReady ? $"无双 {pct}%!" : $"无双 {pct}%";
        if (musouReady != _lastMusouReady)
        {
            _lastMusouReady = musouReady;
            if (_musouIcon != null && _uiNormalMat != null && _uiGrayscaleMat != null)
                _musouIcon.Material = new AssetRef<Material>(musouReady ? _uiNormalMat : _uiGrayscaleMat);
            if (_musouFrame != null)
                _musouFrame.Color = musouReady ? new Color(1f, 0.88f, 0.28f, 1f) : new Color(0.55f, 0.58f, 0.62f, 0.55f);
            if (_musouBtnLabel != null)
                _musouBtnLabel.TextValue = musouReady ? "U 无双!" : $"U {pct}%";
        }

        if (boss != null)
        {
            if (_bossNameText != null)
            {
                string phaseTag = boss.Dead ? "已击破"
                    : bossController.IsStaggered ? "破防硬直!"
                    : bossController.IsEnraged ? "二阶段·狂暴"
                    : "一阶段";
                string bossHeader = $"温侯 · 吕布  [{phaseTag}]";
                if (!string.Equals(bossHeader, _bossNameText.TextValue, StringComparison.Ordinal))
                    _bossNameText.TextValue = bossHeader;
            }
            float hp01 = boss.Health.MaxHp > 0 ? Math.Clamp(boss.Health.Hp / (float)boss.Health.MaxHp, 0f, 1f) : 0f;
            float poise01 = Math.Clamp(bossController.SuperArmorPercent, 0f, 1f);
            if (_bossHpFill != null) _bossHpFill.FillAmount = hp01;
            if (_bossPoiseFill != null) _bossPoiseFill.FillAmount = poise01;
            if (_bossStatusText != null)
            {
                string bossSummary = $"HP {(int)MathF.Round(hp01 * 100f)}%  霸体 {(int)MathF.Round(poise01 * 100f)}%";
                if (!string.Equals(bossSummary, _lastBossSummary, StringComparison.Ordinal))
                {
                    _lastBossSummary = bossSummary;
                    _bossStatusText.TextValue = bossSummary;
                }
            }
        }

        if (comboCount != _lastDisplayedCombo)
        {
            _lastDisplayedCombo = comboCount;
            if (_comboGroup != null) _comboGroup.Enabled = comboCount > 1;
            if (_comboText != null) _comboText.TextValue = comboCount > 1 ? $"{comboCount}" : string.Empty;
        }
    }

    private void ApplyHeroIconSet(string heroName)
    {
        string prefix = heroName switch
        {
            "ZhaoYun" => "ZhaoYun",
            "LiuBei" => "LiuBei",
            "ZhangFei" => "ZhangFei",
            _ => "GuanYu",
        };
        if (_leaderPortrait != null) BindSprite(_leaderPortrait, $"head_{prefix.ToLowerInvariant()}");
        if (_skillIcons[0] != null) BindSprite(_skillIcons[0]!, $"SkillIcon_{prefix}_Skill1");
        if (_skillIcons[1] != null) BindSprite(_skillIcons[1]!, $"SkillIcon_{prefix}_Skill2");
        if (_skillIcons[2] != null) BindSprite(_skillIcons[2]!, $"SkillIcon_{prefix}_Beidong");
        if (_musouIcon != null) BindSprite(_musouIcon, $"SkillIcon_{prefix}_Musou");
    }

    public void DisposeHud()
    {
        if (_canvasRoot != null && !_canvasRoot.IsDisposed) _canvasRoot.Dispose();
        if (_eventSystemGo != null && !_eventSystemGo.IsDisposed) _eventSystemGo.Dispose();
        _canvasRoot = null;
        _eventSystemGo = null;
        _joystick = null;
        _sprites.Clear();
    }

    private void LoadUiSprites()
    {
        _sprites.Clear();
        string? manifestPath = ResolveAssetPath("Assets/Data/TaoYuan/SanguoBattleUiManifest.json");
        if (manifestPath == null || !File.Exists(manifestPath))
        {
            Debug.LogWarning("[SanguoHUD] SanguoBattleUiManifest.json not found! Check Project.Current.RootPath / Application.DataPath.");
            return;
        }
        try
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(manifestPath)!, "..", "..", ".."));
            string json = File.ReadAllText(manifestPath);
            var map = JsonSerializer.Deserialize<Dictionary<string, BattleUiSpriteEntry>>(json);
            if (map == null) return;
            foreach (KeyValuePair<string, BattleUiSpriteEntry> kv in map)
            {
                Texture2D? tex = null;
                if (Guid.TryParse(kv.Value.Guid, out Guid g))
                {
                    var texRef = new AssetRef<Texture2D>(g);
                    texRef.EnsureLoaded();
                    tex = texRef.Res;
                }
                if (tex == null && !string.IsNullOrEmpty(kv.Value.Path))
                {
                    string abs = Path.Combine(projectRoot, kv.Value.Path.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(abs))
                        tex = Texture2D.FromFile(abs, generateMipmaps: false, srgbSampling: false);
                }
                if (tex != null)
                    _sprites[kv.Key] = Sprite.CreateFullTexture(tex, 100f);
            }
            Debug.Log($"[SanguoHUD] loaded {_sprites.Count}/{map.Count} UI sprites from {manifestPath}");
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SanguoHUD] sprite manifest load failed: " + ex.Message);
        }
    }

    private void BindSprite(Image img, string key)
    {
        if (_sprites.TryGetValue(key, out Sprite? sp))
            img.OverrideSprite = sp;
    }

    private void CreateActionButton(
        GameObject parent, string name, string ringKey, string iconKey, string keyBadge,
        Float2 pos, float diameter, float iconSize, Action onClick,
        out Image? iconOut, out Image? cdMaskOut, out Text? cdTextOut)
    {
        var go = new GameObject(name);
        go.SetParent(parent, worldPositionStays: false);
        var rt = go.EnsureRectTransform();
        rt.AnchorMin = new Float2(0.5f, 0.5f);
        rt.AnchorMax = new Float2(0.5f, 0.5f);
        rt.AnchoredPosition = pos;
        rt.SizeDelta = new Float2(diameter, diameter);

        var ring = go.AddComponent<Image>();
        BindSprite(ring, ringKey);
        ring.Type = ImageType.Simple;
        ring.Color = Color.White;
        ring.RaycastTarget = true;

        var btn = go.AddComponent<Button>();
        btn.OnClick += onClick;

        iconOut = CreateImage(go, "Icon", iconKey, Float2.Zero, new Float2(iconSize, iconSize),
            Color.White, anchorCenter: true, raycast: false);

        var mask = CreateImage(go, "CdMask", "SkillCDMask", Float2.Zero, new Float2(diameter - 8f, diameter - 8f),
            new Color(0.02f, 0.02f, 0.04f, 0.72f), anchorCenter: true, raycast: false);
        mask.Type = ImageType.Filled;
        mask.FillMethod = FillMethod.Radial360;
        mask.FillOrigin = 2; // Top
        mask.FillClockwise = true;
        mask.FillAmount = 0f;
        mask.GameObject.Enabled = false;
        cdMaskOut = mask;

        cdTextOut = CreateLabel(go, "CdText", string.Empty, 18,
            new Color(1f, 0.96f, 0.85f, 1f), Float2.Zero, new Float2(diameter, 26f),
            _outlinedTextMat, TAlignment.CenterMiddle, anchorCenter: true);

        CreateLabel(go, "KeyBadge", keyBadge, 14,
            new Color(1f, 0.95f, 0.72f, 1f), new Float2(0f, -diameter * 0.44f), new Float2(38f, 20f),
            _outlinedTextMat, TAlignment.CenterMiddle, anchorCenter: true);
    }

    private static GameObject CreateAnchor(GameObject parent, string name, Float2 min, Float2 max, Float2 pos)
    {
        var go = new GameObject(name);
        go.SetParent(parent, worldPositionStays: false);
        var rt = go.EnsureRectTransform();
        rt.AnchorMin = min;
        rt.AnchorMax = max;
        rt.Pivot = new Float2(0.5f, 0.5f);
        rt.AnchoredPosition = pos;
        rt.SizeDelta = Float2.Zero;
        return go;
    }

    private Image CreateImage(GameObject parent, string name, string spriteKey, Float2 pos, Float2 size,
        Color color, bool anchorCenter = false, bool raycast = false)
    {
        var go = new GameObject(name);
        go.SetParent(parent, worldPositionStays: false);
        var rt = go.EnsureRectTransform();
        Float2 anchor = anchorCenter ? new Float2(0.5f, 0.5f) : new Float2(0f, 1f);
        rt.AnchorMin = anchor;
        rt.AnchorMax = anchor;
        rt.Pivot = new Float2(0.5f, 0.5f);
        rt.AnchoredPosition = pos;
        rt.SizeDelta = size;
        var img = go.AddComponent<Image>();
        BindSprite(img, spriteKey);
        img.Type = ImageType.Simple;
        img.Color = color;
        img.RaycastTarget = raycast;
        return img;
    }

    private Image CreateFilledBar(GameObject parent, string name, string spriteKey, Float2 pos, Float2 size,
        Color color, bool anchorCenter = false)
    {
        var img = CreateImage(parent, name, spriteKey, pos, size, color, anchorCenter, raycast: false);
        img.Type = ImageType.Filled;
        img.FillMethod = FillMethod.Horizontal;
        img.FillOrigin = 0; // Left
        img.FillAmount = 1f;
        return img;
    }

    private static Text CreateLabel(
        GameObject parent, string name, string content, int fontSize,
        Color color, Float2 anchoredPos, Float2 size, Material? material,
        TAlignment alignment = TAlignment.CenterMiddle, bool anchorCenter = false)
    {
        var go = new GameObject(name);
        go.SetParent(parent, worldPositionStays: false);
        var rt = go.EnsureRectTransform();
        Float2 anchor = anchorCenter ? new Float2(0.5f, 0.5f) : new Float2(0f, 1f);
        rt.AnchorMin = anchor;
        rt.AnchorMax = anchor;
        rt.Pivot = new Float2(0.5f, 0.5f);
        rt.AnchoredPosition = anchoredPos;
        rt.SizeDelta = size;
        var text = go.AddComponent<Text>();
        text.TextValue = content;
        text.Size = fontSize;
        text.Alignment = alignment;
        text.HorizontalOverflow = HorizontalWrapMode.Wrap;
        text.VerticalOverflow = VerticalWrapMode.Overflow;
        text.TextColor = color;
        text.Quality = FontQuality.High;
        if (material != null)
            text.Material = new AssetRef<Material>(material);
        return text;
    }

    private static string? ResolveAssetPath(string relPath)
        => SanGuoXEngine.Data.SanguoProjectPaths.ResolveFile(relPath);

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
