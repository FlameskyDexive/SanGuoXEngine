from pathlib import Path


BUILDER = Path(__file__).parents[2] / ".." / "Assets" / "Editor" / "Sanguo" / "SanguoSceneBuilder.cs"


def test_scene_builder_defers_lod_renderer_binding_until_all_nodes_exist():
    source = BUILDER.resolve().read_text(encoding="utf-8")
    node_loop = source.index("for (int i = 0; i < nodes.GetArrayLength(); i++)")
    deferred_resolution = source.index("ResolvePendingLodRenderers(pendingLodRenderers, rendererByPath, warnings);", node_loop)
    assert node_loop < deferred_resolution
    assert "pendingLodRenderers.Add" in source
    assert "LOD renderer '{rendererPath}' was not found" in source
