System.Type panelType = null;
foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies()) {
    var type = assembly.GetType("XEngine.Editor.GUI.Panels.GameViewPanel");
    if (type != null) { panelType = type; break; }
}
if (panelType == null) return "GameViewPanel type not found.";
var active = panelType.GetProperty("ActiveInstance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null);
if (active == null) return "GameViewPanel is not active. Open a visible Game panel first.";
var resolution = panelType.GetField("_resolutionIndex", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
if (resolution == null) return "GameView resolution field not found.";
resolution.SetValue(active, 7); // Full HD (1920x1080).
panelType.GetMethod("RequestRender", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)?.Invoke(active, null);
return "GameView resolution index=7 (1920x1080)";
