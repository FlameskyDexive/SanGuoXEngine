// In Editor Play, records the role-fixture camera and first hero presentation state. Run with
// SANGUO_ROLE_FIXTURE=close or mid before launching the editor; this does not move the camera.

var scene = XEngine.Runtime.Resources.Scene.Current;
if (scene == null || !XEngine.Runtime.Application.IsPlaying)
    return "TaoYuanBattle must be open in Play mode.";

XEngine.Runtime.Camera? camera = null;
object? firstPresenter = null;
XEngine.Runtime.GameObject? firstRole = null;
System.Type? presenterType = null;
foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
{
    presenterType = assembly.GetType("SanGuoXEngine.Battle.SanguoActorPresenter");
    if (presenterType != null) break;
}
foreach (var go in scene.AllObjects)
{
    foreach (var component in go.GetComponents())
    {
        if (component is XEngine.Runtime.Camera c && go.Name == "Battle Camera") camera = c;
        if (presenterType != null && presenterType.IsInstanceOfType(component)
            && firstPresenter == null)
        {
            firstPresenter = component;
            firstRole = go;
        }
    }
}
if (camera == null || firstRole == null) return "Battle Camera or role presenter not found.";

var cameraPosition = camera.Transform.Position;
var rolePosition = firstRole.Transform.Position;
float distance = XEngine.Vector.Float3.Distance(cameraPosition, rolePosition);
int skinned = firstRole.GetComponentsInChildren<XEngine.Runtime.SkinnedMeshRenderer>(includeInactive: true).Count;
int meshes = 0;
foreach (var renderer in firstRole.GetComponentsInChildren<XEngine.Runtime.SkinnedMeshRenderer>(includeInactive: true))
    if (renderer.Mesh.Res != null) meshes++;

var stats = XEngine.Runtime.Rendering.RenderStats.Last;
return "fixture=" + (System.Environment.GetEnvironmentVariable("SANGUO_ROLE_FIXTURE") ?? "none")
    + " camera=" + cameraPosition.X + "," + cameraPosition.Y + "," + cameraPosition.Z
    + " fov=" + camera.FieldOfView + " renderScale=" + camera.RenderScale
    + " role=" + firstRole.Name + " rolePos=" + rolePosition.X + "," + rolePosition.Y + "," + rolePosition.Z
    + " distance=" + distance + " skinnedRenderers=" + skinned + " meshesLoaded=" + meshes
    + " drawCalls=" + stats.DrawCalls + " triangles=" + stats.Triangles
    + " gpuMs=" + stats.GpuFrameTimeMs + " presentFps=" + stats.PresentFps;
