System.Type gameViewPanel = null;
foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies()) { var t = assembly.GetType("XEngine.Editor.GUI.Panels.GameViewPanel"); if (t != null) { gameViewPanel = t; break; } }
if (gameViewPanel == null) return "GameViewPanel type not found";
var open = gameViewPanel.GetMethod("Open", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
open?.Invoke(null, null);
var active = gameViewPanel.GetProperty("ActiveInstance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null);
return "active=" + (active != null) + " type=" + (active?.GetType().FullName ?? "null");
