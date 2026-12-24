using System;

using XEngine.Vector;

namespace SanGuoXEngine.Battle;

public enum LvBuAttackPattern
{
    None = 0,
    HalberdSlam = 1,
    SweepingCleave = 2,
    DemonicCharge = 3,
}

/// <summary>
/// Commercial ARPG multi-phase Boss AI state machine for LvBu (Node S4.3):
/// tracks Phase 1 / Phase 2 enrage (< 50% HP), super-armor poise bar with stagger break,
/// and telegraphed AoE slam / sweeping cleave / charge attacks.
/// </summary>
public sealed class SanguoBossController
{
    public const int LvBuActorId = 900001;

    public float MaxSuperArmor { get; set; } = 300f;
    public float SuperArmor { get; private set; } = 300f;
    public float StaggerRemaining { get; private set; }
    public bool IsEnraged { get; private set; }
    public LvBuAttackPattern ActivePattern { get; private set; } = LvBuAttackPattern.None;
    public float TelegraphRemaining { get; private set; }
    public float TelegraphDuration { get; private set; }
    public Float2 TelegraphCenter { get; private set; }
    public float TelegraphRadius { get; private set; }
    public float PatternCooldown { get; private set; } = 1.5f;

    private int _patternCycle;

    public bool IsStaggered => StaggerRemaining > 0f;
    public bool IsTelegraphing => ActivePattern != LvBuAttackPattern.None && TelegraphRemaining > 0f;
    public float SuperArmorPercent => MaxSuperArmor > 0f ? Math.Clamp(SuperArmor / MaxSuperArmor, 0f, 1f) : 0f;

    public void Reset()
    {
        SuperArmor = MaxSuperArmor;
        StaggerRemaining = 0f;
        IsEnraged = false;
        ActivePattern = LvBuAttackPattern.None;
        TelegraphRemaining = 0f;
        TelegraphDuration = 0f;
        PatternCooldown = 1.5f;
        _patternCycle = 0;
    }

    /// <summary>
    /// Applies poise damage to LvBu's super-armor bar. Returns true on the frame armor breaks
    /// and LvBu enters a 2.5s stagger vulnerability window.
    /// </summary>
    public bool ApplyPoiseDamage(float poiseDamage)
    {
        if (IsStaggered || poiseDamage <= 0f) return false;
        SuperArmor = MathF.Max(0f, SuperArmor - poiseDamage);
        if (SuperArmor <= 0f)
        {
            StaggerRemaining = 2.5f;
            ActivePattern = LvBuAttackPattern.None;
            TelegraphRemaining = 0f;
            return true;
        }
        return false;
    }

    public readonly struct BossStepOutput
    {
        public bool StartedTelegraph { get; init; }
        public bool TriggeredImpact { get; init; }
        public LvBuAttackPattern Pattern { get; init; }
        public Float2 ImpactCenter { get; init; }
        public float ImpactRadius { get; init; }
        public float DamageMultiplier { get; init; }
        public bool EnteredPhase2 { get; init; }
    }

    public BossStepOutput Tick(
        SanguoFieldActor boss,
        SanguoFieldActor? target,
        float deltaTime,
        SanguoNavMotor? navMotor = null,
        SanguoTerrainHeightField? heightField = null)
    {
        bool enteredPhase2 = false;
        if (!IsEnraged && boss.Health.MaxHp > 0 && boss.Health.Hp <= boss.Health.MaxHp * 0.5f)
        {
            IsEnraged = true;
            enteredPhase2 = true;
        }

        if (IsStaggered)
        {
            StaggerRemaining = MathF.Max(0f, StaggerRemaining - deltaTime);
            boss.Motor.Stop();
            if (StaggerRemaining <= 0f)
                SuperArmor = MaxSuperArmor;
            return new BossStepOutput { EnteredPhase2 = enteredPhase2 };
        }

        // Slowly regenerate super-armor when not staggered.
        SuperArmor = MathF.Min(MaxSuperArmor, SuperArmor + deltaTime * 12f);

        if (ActivePattern != LvBuAttackPattern.None)
        {
            TelegraphRemaining -= deltaTime;
            if (TelegraphRemaining <= 0f)
            {
                LvBuAttackPattern impactPattern = ActivePattern;
                Float2 center = TelegraphCenter;
                float radius = TelegraphRadius;
                ActivePattern = LvBuAttackPattern.None;
                PatternCooldown = IsEnraged ? 1.8f : 2.8f;

                if (impactPattern == LvBuAttackPattern.DemonicCharge && target != null)
                {
                    Float2 delta = center - boss.Position;
                    float len = Float2.Length(delta);
                    if (len > 0.1f)
                    {
                        Float2 stopOffset = delta * (MathF.Min(1.5f, len) / len);
                        Float2 goal = center - stopOffset;
                        if (navMotor != null)
                        {
                            Float2 moveDelta = goal - boss.Position;
                            navMotor.ApplyRootDisplacement(boss, new Float3(moveDelta.X, 0f, moveDelta.Y), heightField);
                        }
                        else
                        {
                            boss.Position = goal;
                        }
                    }
                }

                return new BossStepOutput
                {
                    TriggeredImpact = true,
                    Pattern = impactPattern,
                    ImpactCenter = center,
                    ImpactRadius = radius,
                    DamageMultiplier = impactPattern == LvBuAttackPattern.HalberdSlam
                        ? (IsEnraged ? 2.2f : 1.75f)
                        : (IsEnraged ? 1.6f : 1.3f),
                    EnteredPhase2 = enteredPhase2,
                };
            }

            boss.Motor.Stop();
            return new BossStepOutput { EnteredPhase2 = enteredPhase2 };
        }

        PatternCooldown = MathF.Max(0f, PatternCooldown - deltaTime);
        if (target == null || target.Dead)
            return new BossStepOutput { EnteredPhase2 = enteredPhase2 };

        float dist = Float2.Length(target.Position - boss.Position);
        if (PatternCooldown <= 0f && dist <= 12f)
        {
            LvBuAttackPattern next = (_patternCycle++ % 3) switch
            {
                0 => LvBuAttackPattern.HalberdSlam,
                1 => LvBuAttackPattern.SweepingCleave,
                _ => dist > 4.5f ? LvBuAttackPattern.DemonicCharge : LvBuAttackPattern.HalberdSlam,
            };

            boss.Motor.FaceTowards(target.Position);
            boss.Motor.Stop();
            ActivePattern = next;
            TelegraphDuration = next switch
            {
                LvBuAttackPattern.HalberdSlam => IsEnraged ? 0.85f : 1.15f,
                LvBuAttackPattern.SweepingCleave => IsEnraged ? 0.65f : 0.90f,
                _ => IsEnraged ? 0.75f : 1.0f,
            };
            TelegraphRemaining = TelegraphDuration;
            TelegraphCenter = next == LvBuAttackPattern.SweepingCleave
                ? boss.Position + boss.Facing * 2.5f
                : target.Position;
            TelegraphRadius = next switch
            {
                LvBuAttackPattern.HalberdSlam => IsEnraged ? 6.0f : 5.0f,
                LvBuAttackPattern.SweepingCleave => 4.2f,
                _ => 3.5f,
            };
            boss.StateMachine.TryStartAttack(TelegraphDuration + 0.35f);

            return new BossStepOutput
            {
                StartedTelegraph = true,
                Pattern = next,
                ImpactCenter = TelegraphCenter,
                ImpactRadius = TelegraphRadius,
                EnteredPhase2 = enteredPhase2,
            };
        }

        if (dist > 3.2f)
        {
            if (navMotor != null)
            {
                float targetY = heightField?.SampleHeight(target.Position.X, target.Position.Y, SanguoTerrainHeightField.DefaultFallbackY)
                    ?? SanguoTerrainHeightField.DefaultFallbackY;
                boss.Motor.Stop();
                navMotor.TickAiChase(boss, target.Position, targetY, boss.Motor.Speed, 3.0f, deltaTime, heightField);
            }
            else
            {
                boss.Motor.MoveTo(target.Position);
            }
            boss.StateMachine.TryRun();
        }
        else
        {
            boss.Motor.FaceTowards(target.Position);
            boss.Motor.Stop();
        }

        return new BossStepOutput { EnteredPhase2 = enteredPhase2 };
    }
}
