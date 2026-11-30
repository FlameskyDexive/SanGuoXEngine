from pathlib import Path

OLD = "7bad6c9b-6a32-5878-2b9d-5e750a77e3b3"
IMPORTED = "3a1f01c3-403d-7e32-1eb2-8dc8c9a9f2c0"


def test_taoyuan_rock_mesh_references_use_imported_slot_guid():
    for name in ("TaoYuan.scene", "TaoYuanBattle.scene"):
        text = (Path(__file__).parents[3] / "Assets" / "Scenes" / name).read_text()
        assert OLD not in text
        assert text.count(IMPORTED) == 83
