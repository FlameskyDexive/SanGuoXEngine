using System;
using System.Collections.Generic;

using XEngine.Runtime;
using XEngine.Runtime.Rendering;
using XEngine.Runtime.Resources;
using XEngine.Timeline;

namespace SanGuoXEngine.Battle;

/// <summary>
/// Timeline cutscene orchestrator (Node S5.3): builds and plays Boss Intro and Musou Ultimate
/// cutscenes using XEngine's upgraded <see cref="PlayableDirector"/>, <see cref="CinemachineShotTrack"/>,
/// <see cref="VolumeTrack"/>, and <see cref="SignalTrack"/>/<see cref="SignalReceiver"/> (E5.3).
/// </summary>
public sealed class SanguoCutsceneDirector : MonoBehaviour
{
    private PlayableDirector? _director;
    private SignalReceiver? _receiver;
    private GameObject? _introWideShot;
    private GameObject? _introCloseShot;
    private Volume? _cutsceneVolume;

    public bool IsCutscenePlaying => _director != null && _director.IsPlaying;
    public int FiredSignalCount { get; private set; }
    public string LastSignalName { get; private set; } = string.Empty;

    public event Action<string>? CutsceneSignal;

    public void Initialize(Scene scene)
    {
        _director = GetComponent<PlayableDirector>() ?? AddComponent<PlayableDirector>();
        _receiver = GetComponent<SignalReceiver>() ?? AddComponent<SignalReceiver>();
        _receiver.SignalRaised += HandleSignal;

        _introWideShot = new GameObject("CutsceneShot_BossIntroWide") { Enabled = false };
        _introCloseShot = new GameObject("CutsceneShot_BossIntroLvBu") { Enabled = false };
        var volGo = new GameObject("CutsceneGradeVolume");
        _cutsceneVolume = volGo.AddComponent<Volume>();
        _cutsceneVolume.Weight = 0f;

        scene.Add(_introWideShot);
        scene.Add(_introCloseShot);
        scene.Add(volGo);
    }

    public TimelineAsset BuildBossIntroTimeline()
    {
        var asset = new TimelineAsset { Duration = 3.2 };

        var shots = new CinemachineShotTrack { Name = "BossIntroShots" };
        shots.Clips.Add(new CinemachineShotClip
        {
            Schedule = new TimelineClipSchedule { Start = 0.0, Duration = 1.6 },
            VirtualCameraObject = _introWideShot,
        });
        shots.Clips.Add(new CinemachineShotClip
        {
            Schedule = new TimelineClipSchedule { Start = 1.6, Duration = 1.6 },
            VirtualCameraObject = _introCloseShot,
        });

        var volTrack = new VolumeTrack { Name = "BossIntroGrade" };
        volTrack.Clips.Add(new VolumeTrackClip
        {
            Schedule = new TimelineClipSchedule { Start = 0.0, Duration = 3.2 },
            PeakWeight = 0.85f,
        });

        var signals = new SignalTrack { Name = "BossIntroCues" };
        signals.Markers.Add(new SignalMarker { Time = 0.35, Name = "BossBannerShow" });
        signals.Markers.Add(new SignalMarker { Time = 1.75, Name = "BossRoar" });
        signals.Markers.Add(new SignalMarker { Time = 3.15, Name = "BossIntroEnd" });

        asset.Tracks.Add(shots);
        asset.Tracks.Add(volTrack);
        asset.Tracks.Add(signals);
        return asset;
    }

    public TimelineAsset BuildMusouCutsceneTimeline()
    {
        var asset = new TimelineAsset { Duration = 0.9 };

        var volTrack = new VolumeTrack { Name = "MusouGrade" };
        volTrack.Clips.Add(new VolumeTrackClip
        {
            Schedule = new TimelineClipSchedule { Start = 0.0, Duration = 0.9 },
            PeakWeight = 1.0f,
        });

        var signals = new SignalTrack { Name = "MusouCues" };
        signals.Markers.Add(new SignalMarker { Time = 0.05, Name = "MusouBannerShow" });
        signals.Markers.Add(new SignalMarker { Time = 0.35, Name = "MusouImpact" });
        signals.Markers.Add(new SignalMarker { Time = 0.88, Name = "MusouEnd" });

        asset.Tracks.Add(volTrack);
        asset.Tracks.Add(signals);
        return asset;
    }

    public void PlayBossIntro() => PlayAsset(BuildBossIntroTimeline());
    public void PlayMusouCutscene() => PlayAsset(BuildMusouCutsceneTimeline());

    public void Step(double deltaTime)
    {
        if (_director != null && _director.IsPlaying)
            _director.Step(deltaTime);
    }

    private void PlayAsset(TimelineAsset asset)
    {
        if (_director == null) return;
        _director.Wrap = DirectorWrapMode.None;
        _director.Timeline = new AssetRef<TimelineAsset>(asset);

        for (int i = 0; i < asset.Tracks.Count; i++)
        {
            if (asset.Tracks[i] is VolumeTrack vt && _cutsceneVolume != null)
                _director.SetBinding(vt, _cutsceneVolume);
            else if (asset.Tracks[i] is SignalTrack st && _receiver != null)
                _director.SetBinding(st, _receiver);
        }

        _director.RebuildGraph();
        _director.Play();
    }

    private void HandleSignal(string signalName)
    {
        FiredSignalCount++;
        LastSignalName = signalName;
        CutsceneSignal?.Invoke(signalName);
    }
}
