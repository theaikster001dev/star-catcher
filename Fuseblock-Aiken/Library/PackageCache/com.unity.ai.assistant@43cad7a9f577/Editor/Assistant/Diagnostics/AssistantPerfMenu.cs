using System.IO;
using Unity.AI.Assistant.Utils.Perf;
using UnityEditor;

namespace Unity.AI.Assistant.Editor.Diagnostics
{
    // Temporary diagnostic instrumentation for UUM-146077.
    [InitializeOnLoad]
    static class AssistantPerfMenu
    {
        const string k_TogglePath = "AI Assistant/Internals/Performance Instrumentation";
        const string k_RevealPath = "AI Assistant/Internals/Reveal Performance Log";

        static AssistantPerfMenu()
        {
            AssistantPerf.Initialize();
        }

        [MenuItem(k_TogglePath, false, 2000)]
        static void Toggle()
        {
            AssistantPerf.SetEnabled(!AssistantPerf.Enabled);
            Menu.SetChecked(k_TogglePath, AssistantPerf.Enabled);
        }

        [MenuItem(k_TogglePath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(k_TogglePath, AssistantPerf.Enabled);
            return true;
        }

        [MenuItem(k_RevealPath, false, 2001)]
        static void Reveal()
        {
            AssistantPerfRecorder.Flush();
            EditorUtility.RevealInFinder(AssistantPerfRecorder.FilePath);
        }

        // Enabled once a recording has created the log, so a log from an earlier session can still
        // be revealed after instrumentation is turned off.
        [MenuItem(k_RevealPath, true)]
        static bool RevealValidate() => CanReveal(AssistantPerfRecorder.FilePath);

        internal static bool CanReveal(string logPath) => File.Exists(logPath);
    }
}
