using System;
using System.Buffers.Binary;
using System.IO;

using XEngine.Runtime;
using XEngine.Runtime.Audio;
using XEngine.Runtime.Resources;

namespace SanGuoXEngine.Audio;

/// <summary>
/// Commercial ARPG Audio Director (Node S5.2): routes BGM, combat SFX, and Boss stingers
/// through an <see cref="AudioMixer"/> (Master -> BGM / SFX / Boss) with BGM ducking on
/// Musou/Boss roars, overlapping pooled <see cref="AudioSource.PlayOneShot(AudioClip, float, float)"/>
/// (E5.2), and randomized non-repeating <see cref="AudioEventAsset"/> cues with cooldown gating.
/// Loads authored <c>Assets/Audio/*.ogg|*.wav</c> files when present, falling back to rich
/// multi-harmonic synthesized battle PCM cues so combat always has crisp, layered feedback.
/// </summary>
public sealed class SanguoAudioDirector : MonoBehaviour
{
    private AudioMixer? _mixer;
    private AudioSource? _effects;
    private AudioSource? _music;
    private AudioEventAsset? _hitEvent;
    private AudioEventAsset? _skillEvent;
    private AudioEventAsset? _bossSlamEvent;
    private AudioEventAsset? _musouEvent;
    private AudioClip? _battleBgmClip;
    private readonly Random _rng = new(1337);
    private float _bgmDuckRemaining;

    public int PlayedHitEvents { get; private set; }
    public int PlayedSkillEvents { get; private set; }
    public int PlayedBossEvents { get; private set; }
    public int PlayedMusouEvents { get; private set; }
    public bool BattleLoopStarted { get; private set; }
    public AudioMixer? Mixer => _mixer;
    public bool IsBgmDucked => _bgmDuckRemaining > 0f;

    public override void OnAddedToScene()
    {
        _mixer = new AudioMixer();
        var bgmGroup = _mixer.AddGroup("BGM");
        bgmGroup.VolumeDB = -4f;
        var sfxGroup = _mixer.AddGroup("SFX");
        sfxGroup.VolumeDB = 0f;

        _effects = GetComponent<AudioSource>() ?? AddComponent<AudioSource>();
        _effects.Spatial = false;
        _effects.Mixer = new AssetRef<AudioMixer>(_mixer);
        _effects.MixerGroup = "SFX";
        _effects.Volume = 0.78f;

        _music = AddComponent<AudioSource>();
        _music.Spatial = false;
        _music.Mixer = new AssetRef<AudioMixer>(_mixer);
        _music.MixerGroup = "BGM";
        _music.Volume = 0.24f;
        _music.Loop = true;

        BuildAudioEvents();
    }

    public override void Update()
    {
        if (_bgmDuckRemaining > 0f)
        {
            _bgmDuckRemaining = MathF.Max(0f, _bgmDuckRemaining - Time.DeltaTime);
            if (_music != null)
                _music.Volume = _bgmDuckRemaining > 0f ? 0.08f : 0.24f;
        }
    }

    public void StartBattleLoop()
    {
        if (_music == null || BattleLoopStarted) return;
        _battleBgmClip ??= TryLoadAssetClip("Assets/Audio/BGM_TaoYuan.ogg")
            ?? TryLoadAssetClip("Assets/Audio/BGM_TaoYuan.wav")
            ?? CreatePentatonicBattleLoop("sanguo-taoyuan-bgm");
        _music.Clip = _battleBgmClip;
        _music.Play();
        BattleLoopStarted = true;
    }

    public void PlayHit()
    {
        if (_effects == null || _hitEvent == null) return;
        PlayEvent(_hitEvent, ref _hitCounter);
        PlayedHitEvents++;
    }

    public void PlaySkill()
    {
        if (_effects == null || _skillEvent == null) return;
        PlayEvent(_skillEvent, ref _skillCounter);
        PlayedSkillEvents++;
    }

    public void PlayBossSlam()
    {
        if (_effects == null || _bossSlamEvent == null) return;
        TriggerBgmDuck(0.8f);
        PlayEvent(_bossSlamEvent, ref _bossCounter);
        PlayedBossEvents++;
    }

    public void PlayMusou()
    {
        if (_effects == null || _musouEvent == null) return;
        TriggerBgmDuck(1.4f);
        PlayEvent(_musouEvent, ref _musouCounter);
        PlayedMusouEvents++;
    }

    public void TriggerBgmDuck(float durationSeconds)
    {
        _bgmDuckRemaining = MathF.Max(_bgmDuckRemaining, durationSeconds);
        if (_music != null) _music.Volume = 0.08f;
    }

    private int _hitCounter;
    private int _skillCounter;
    private int _bossCounter;
    private int _musouCounter;

    private void PlayEvent(AudioEventAsset ev, ref int fallbackCounter)
    {
        float now = (float)Time.TimeSinceStartup + (fallbackCounter++ * 0.05f);
        if (_effects != null && ev.TryResolveTrigger(_rng, now, _effects.ActiveOneShotCount,
                out AudioClip? clip, out float vol, out float pitch) && clip != null)
        {
            _effects.PlayOneShot(clip, vol, pitch);
        }
    }

    private void BuildAudioEvents()
    {
        _hitEvent = new AudioEventAsset
        {
            VolumeMin = 0.78f, VolumeMax = 0.96f,
            PitchMin = 0.90f, PitchMax = 1.12f,
            CooldownSeconds = 0.035f, MaxConcurrentVoices = 8,
            MixerGroup = "SFX",
        };
        _hitEvent.Clips.Add(new AssetRef<AudioClip>(TryLoadAssetClip("Assets/Audio/SFX_Hit_01.ogg") ?? CreateBladeImpactClip("sfx-hit-1", 720f, 0.09f)));
        _hitEvent.Clips.Add(new AssetRef<AudioClip>(TryLoadAssetClip("Assets/Audio/SFX_Hit_02.ogg") ?? CreateBladeImpactClip("sfx-hit-2", 860f, 0.08f)));
        _hitEvent.Clips.Add(new AssetRef<AudioClip>(TryLoadAssetClip("Assets/Audio/SFX_Hit_03.ogg") ?? CreateBladeImpactClip("sfx-hit-3", 620f, 0.10f)));

        _skillEvent = new AudioEventAsset
        {
            VolumeMin = 0.85f, VolumeMax = 1.0f,
            PitchMin = 0.94f, PitchMax = 1.06f,
            CooldownSeconds = 0.06f, MaxConcurrentVoices = 6,
            MixerGroup = "SFX",
        };
        _skillEvent.Clips.Add(new AssetRef<AudioClip>(TryLoadAssetClip("Assets/Audio/SFX_Slash_01.ogg") ?? CreateBladeImpactClip("sfx-skill-1", 420f, 0.22f)));
        _skillEvent.Clips.Add(new AssetRef<AudioClip>(TryLoadAssetClip("Assets/Audio/SFX_Slash_02.ogg") ?? CreateBladeImpactClip("sfx-skill-2", 510f, 0.20f)));

        _bossSlamEvent = new AudioEventAsset
        {
            VolumeMin = 0.95f, VolumeMax = 1.0f,
            PitchMin = 0.92f, PitchMax = 1.02f,
            CooldownSeconds = 0.12f, MaxConcurrentVoices = 4,
            MixerGroup = "SFX",
        };
        _bossSlamEvent.Clips.Add(new AssetRef<AudioClip>(TryLoadAssetClip("Assets/Audio/SFX_BossSlam.ogg") ?? CreateBladeImpactClip("sfx-boss-slam", 110f, 0.45f)));

        _musouEvent = new AudioEventAsset
        {
            VolumeMin = 1.0f, VolumeMax = 1.0f,
            PitchMin = 0.98f, PitchMax = 1.02f,
            CooldownSeconds = 0.25f, MaxConcurrentVoices = 2,
            MixerGroup = "SFX",
        };
        _musouEvent.Clips.Add(new AssetRef<AudioClip>(TryLoadAssetClip("Assets/Audio/SFX_Musou.ogg") ?? CreateBladeImpactClip("sfx-musou", 240f, 0.65f)));
    }

    private static AudioClip? TryLoadAssetClip(string relPath)
    {
        string[] roots = [Directory.GetCurrentDirectory(), AppContext.BaseDirectory];
        for (int r = 0; r < roots.Length; r++)
        {
            string? dir = roots[r];
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string full = Path.Combine(dir, relPath);
                if (File.Exists(full))
                    return new AudioClip(full, streamFromDisk: false);
                dir = Directory.GetParent(dir)?.FullName;
            }
        }
        return null;
    }

    private static AudioClip CreateBladeImpactClip(string name, float baseFreq, float seconds)
    {
        const int sampleRate = 22050;
        int count = Math.Max(1, (int)(sampleRate * seconds));
        byte[] wav = AllocWav(count, sampleRate);
        uint noiseState = (uint)name.GetHashCode() | 1u;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sampleRate;
            float norm = t / seconds;
            float env = MathF.Min(1f, t / 0.008f) * MathF.Pow(1f - norm, 1.8f);
            // Frequency downward sweep + metallic harmonic + transient noise burst.
            float freq = baseFreq * (1.25f - 0.55f * norm);
            float tone = MathF.Sin(t * freq * MathF.Tau) * 0.55f
                       + MathF.Sin(t * freq * 2.31f * MathF.Tau) * 0.25f;
            noiseState ^= noiseState << 13;
            noiseState ^= noiseState >> 17;
            noiseState ^= noiseState << 5;
            float noise = ((noiseState & 0xFFFF) / 32768f - 1f) * MathF.Exp(-t * 28f) * 0.45f;
            float v = Math.Clamp((tone + noise) * env * 0.65f, -1f, 1f);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + i * 2), (short)(v * short.MaxValue));
        }

        return new AudioClip(wav) { ClipName = name };
    }

    private static AudioClip CreatePentatonicBattleLoop(string name)
    {
        const int sampleRate = 22050;
        const float seconds = 4.0f;
        int count = (int)(sampleRate * seconds);
        byte[] wav = AllocWav(count, sampleRate);
        // D minor pentatonic war-drum + guzheng-like pluck progression.
        float[] notes = [146.83f, 174.61f, 196.00f, 220.00f, 261.63f, 220.00f, 196.00f, 174.61f];
        float beatLen = seconds / notes.Length;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sampleRate;
            int beat = Math.Min(notes.Length - 1, (int)(t / beatLen));
            float localT = t - beat * beatLen;
            float f = notes[beat];
            float pluck = MathF.Sin(t * f * MathF.Tau) * MathF.Exp(-localT * 5.0f) * 0.32f;
            float drum = MathF.Sin(localT * (95f - localT * 50f) * MathF.Tau) * MathF.Exp(-localT * 14.0f) * 0.42f;
            float drone = MathF.Sin(t * 73.42f * MathF.Tau) * 0.14f;
            float v = Math.Clamp((pluck + drum + drone) * 0.7f, -1f, 1f);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + i * 2), (short)(v * short.MaxValue));
        }

        return new AudioClip(wav) { ClipName = name };
    }

    private static byte[] AllocWav(int sampleCount, int sampleRate)
    {
        byte[] wav = new byte[44 + sampleCount * 2];
        wav[0] = (byte)'R'; wav[1] = (byte)'I'; wav[2] = (byte)'F'; wav[3] = (byte)'F';
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4), wav.Length - 8);
        wav[8] = (byte)'W'; wav[9] = (byte)'A'; wav[10] = (byte)'V'; wav[11] = (byte)'E';
        wav[12] = (byte)'f'; wav[13] = (byte)'m'; wav[14] = (byte)'t'; wav[15] = (byte)' ';
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24), sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28), sampleRate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34), 16);
        wav[36] = (byte)'d'; wav[37] = (byte)'a'; wav[38] = (byte)'t'; wav[39] = (byte)'a';
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40), sampleCount * 2);
        return wav;
    }
}
