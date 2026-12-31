using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Makes the game that runs on its own on a Windows computer, without Unity. Spork > Make The Windows Game puts it in
    /// Builds/Windows. In batch mode: Spork.EditorTools.SporkWindows.Build, with -buildTo <folder> for another place.
    public static class SporkWindows
    {
        const string Icon = "Assets/Spork/Art/Menu/Icon.png";

        [MenuItem("Spork/Make The Windows Game")]
        public static void Build()
        {
            var args = System.Environment.GetCommandLineArgs().ToList();
            string After(string name) => args.IndexOf(name) is int i && i >= 0 && i + 1 < args.Count ? args[i + 1] : null;
            var folder = After("-buildTo") ?? "Builds/Windows";
            var define = After("-buildDefine");

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Icon);
            if (icon == null) throw new BuildFailedException("The icon is missing: " + Icon);
            // One picture for every size Windows asks for.
            var target = NamedBuildTarget.Standalone;
            PlayerSettings.SetIcons(target, PlayerSettings.GetIconSizes(target, IconKind.Application).Select(_ => icon).ToArray(), IconKind.Application);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(folder, PlayerSettings.productName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                extraScriptingDefines = define != null ? new[] { define } : null,
            });
            var s = report.summary;
            Debug.Log($"[Spork] windows game: {s.result}, {s.totalErrors} errors, {s.totalSize / 1048576} MB, {s.totalTime.TotalSeconds:0} s, {s.outputPath}");
            if (s.result != BuildResult.Succeeded) throw new BuildFailedException("The Windows game could not be made.");
        }
    }
}
