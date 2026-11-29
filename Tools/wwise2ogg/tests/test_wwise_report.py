from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).parents[1]))

from wwise_report import fnv1_32, read_soundbanks_info


def test_fnv1_vectors():
    assert fnv1_32("") == 0x811C9DC5
    assert fnv1_32("a") == 0x050C5D7E
    assert fnv1_32("JWS2_Zhangliang_Talk_01") == 0x606F69BA


def test_soundbanks_info_event_report(tmp_path):
    source = tmp_path / "SoundbanksInfo.xml"
    source.write_text(
        """<SoundBanksInfo Platform='Windows' SchemaVersion='12' SoundbankVersion='135'>
        <SoundBanks><SoundBank Id='1' Language='Chinese'>
          <ShortName>Battle</ShortName><IncludedEvents>
            <Event Id='42' Name='Hit' DurationType='OneShot' DurationMin='0.1' DurationMax='0.2'/>
          </IncludedEvents>
        </SoundBank></SoundBanks></SoundBanksInfo>""",
        encoding="utf-8",
    )
    report = read_soundbanks_info(source)
    assert report["eventCount"] == 1
    assert report["events"][0]["name"] == "Hit"
    assert report["events"][0]["bank"] == "Battle"
    assert report["events"][0]["durationMax"] == 0.2
