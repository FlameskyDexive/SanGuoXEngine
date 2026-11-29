using System;
using System.Buffers.Binary;

using XEngine.Runtime;
using XEngine.Runtime.Resources;

namespace SanGuoXEngine.Audio;

/// <summary>
/// Small editor-demo audio bridge. It keeps the battle event contract independent from Wwise while
/// the source bank converter is still pending. The clips are short generated PCM cues, so Play in
/// the editor produces audible feedback without shipping source-project audio assets.
/// </summary>
public sealed class SanguoAudioDirector : MonoBehaviour
{
    private static AudioClip? s_hitClip;
    private static AudioClip? s_skillClip;
    private static AudioClip? s_battleLoopClip;

    private AudioSource? _effects;
    private AudioSource? _music;

    public int PlayedHitEvents { get; private set; }
    public int PlayedSkillEvents { get; private set; }
    public bool BattleLoopStarted { get; private set; }

    public override void OnAddedToScene()
    {
        _effects = GetComponent<AudioSource>() ?? AddComponent<AudioSource>();
        _effects.Spatial = false;
        _effects.Volume = 0.65f;

        _music = AddComponent<AudioSource>();
        _music.Spatial = false;
        _music.Volume = 0.18f;
        _music.Loop = true;
    }

    public void StartBattleLoop()
    {
        if (_music == null || BattleLoopStarted) return;
        s_battleLoopClip ??= CreateToneClip("sanguo-battle-loop", 196f, 2.4f, 0.16f, 0.08f);
        _music.Clip = s_battleLoopClip;
        _music.Play();
        BattleLoopStarted = true;
    }

    public void PlayHit()
    {
        if (_effects == null) return;
        s_hitClip ??= CreateToneClip("sanguo-hit", 880f, 0.09f, 0.34f, 0.02f);
        _effects.PlayOneShot(s_hitClip);
        PlayedHitEvents++;
    }

    public void PlaySkill()
    {
        if (_effects == null) return;
        s_skillClip ??= CreateToneClip("sanguo-skill", 440f, 0.22f, 0.28f, 0.04f);
        _effects.PlayOneShot(s_skillClip);
        PlayedSkillEvents++;
    }

    private static AudioClip CreateToneClip(string name, float frequency, float seconds,
        float amplitude, float attackSeconds)
    {
        const int sampleRate = 44100;
        int sampleCount = Math.Max(1, (int)(sampleRate * seconds));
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

        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float envelope = MathF.Min(1f, time / Math.Max(0.001f, attackSeconds));
            envelope *= MathF.Max(0f, 1f - time / seconds);
            short sample = (short)(MathF.Sin(time * frequency * MathF.Tau) * amplitude * envelope * short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + i * 2), sample);
        }

        AudioClip clip = new(wav);
        clip.ClipName = name;
        return clip;
    }
}
