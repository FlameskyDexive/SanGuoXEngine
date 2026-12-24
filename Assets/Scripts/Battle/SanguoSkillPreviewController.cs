using System;

using XEngine.Vector;

namespace SanGuoXEngine.Battle;

/// <summary>
/// Offline hero skill preview mode matching jws2 HeroSkillPreview.unity (level 201):
/// cycles all 5 ported heroes, triggers any skill slot with zero cooldown, and supports
/// deterministic phase scrubbing (0..1) for Unity-vs-XEngine contact-sheet verification.
/// </summary>
public sealed class SanguoSkillPreviewController
{
    public static readonly string[] Heroes = ["GuanYu", "ZhaoYun", "LiuBei", "ZhangFei", "LvBu"];
    public static readonly string[] SkillSlots = ["NormalAttack", "Skill1", "Skill2", "Skill3", "Dodge", "Musou"];

    public int HeroIndex { get; private set; }
    public int SkillSlotIndex { get; private set; }
    public float PhaseNormalized { get; private set; }
    public float ActiveDurationSeconds { get; private set; } = 0.6f;
    public bool IsPlaying { get; private set; }

    public string CurrentHero => Heroes[HeroIndex];
    public string CurrentSkillSlot => SkillSlots[SkillSlotIndex];

    public void SelectHero(string heroName)
    {
        for (int i = 0; i < Heroes.Length; i++)
        {
            if (string.Equals(Heroes[i], heroName, StringComparison.OrdinalIgnoreCase))
            {
                HeroIndex = i;
                PhaseNormalized = 0f;
                return;
            }
        }
    }

    public string CycleHero(int step = 1)
    {
        int len = Heroes.Length;
        HeroIndex = ((HeroIndex + step) % len + len) % len;
        PhaseNormalized = 0f;
        return CurrentHero;
    }

    public void SelectSkillSlot(string slot)
    {
        for (int i = 0; i < SkillSlots.Length; i++)
        {
            if (string.Equals(SkillSlots[i], slot, StringComparison.OrdinalIgnoreCase))
            {
                SkillSlotIndex = i;
                PhaseNormalized = 0f;
                return;
            }
        }
    }

    public SanguoVfxFeedback TriggerCurrentSkill(SanguoCombatVfxDirector? director, Float3 origin, Float3 forward, float groundY)
    {
        PhaseNormalized = 0f;
        IsPlaying = true;
        if (director == null)
        {
            ActiveDurationSeconds = 0.5f;
            return default;
        }
        SanguoVfxFeedback fb = director.PlayHeroSkillRecipe(CurrentHero, CurrentSkillSlot, origin, forward, groundY);
        ActiveDurationSeconds = director.GetRecipeDuration(CurrentHero, CurrentSkillSlot);
        return fb;
    }

    public void SetPhaseNormalized(float phase01)
    {
        PhaseNormalized = Math.Clamp(phase01, 0f, 1f);
        IsPlaying = false;
    }

    public void Tick(float deltaTime)
    {
        if (!IsPlaying || deltaTime <= 0f) return;
        float dur = MathF.Max(0.1f, ActiveDurationSeconds);
        PhaseNormalized += deltaTime / dur;
        if (PhaseNormalized >= 1f)
        {
            PhaseNormalized = 1f;
            IsPlaying = false;
        }
    }
}
