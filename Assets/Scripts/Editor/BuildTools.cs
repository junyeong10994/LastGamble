using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastGamble.EditorTools
{
    /// <summary>
    /// 씬 일괄 생성과 Windows 빌드.
    /// 메뉴: Tools > Last Gamble > Build All Scenes / Build Windows Player
    /// 명령줄: -executeMethod LastGamble.EditorTools.BuildTools.BuildAllScenes (또는 BuildWindows) -quit
    /// </summary>
    public static class BuildTools
    {
        public const string WindowsOutput = "Builds/Windows/LastGamble.exe";

        [MenuItem("Tools/Last Gamble/Build All Scenes", priority = 0)]
        public static void BuildAllScenesFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            BuildAllScenes();
            EditorSceneManager.OpenScene(TitleSceneBuilder.ScenePath);
            EditorUtility.DisplayDialog("완료", "Title, Game 씬을 만들었습니다.", "확인");
        }

        public static void BuildAllScenes()
        {
            TitleSceneBuilder.Build();
            GameSceneBuilder.Build();
            BuildSettingsUtil.EnsureScenes();
        }

        [MenuItem("Tools/Last Gamble/Build Windows Player", priority = 20)]
        public static void BuildWindowsFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            BuildWindows();
            EditorUtility.RevealInFinder(WindowsOutput);
        }

        public static void BuildWindows()
        {
            BuildSettingsUtil.EnsureScenes();
            ConfigurePlayer();

            var scenes = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled)
                {
                    scenes.Add(scene.path);
                }
            }

            if (scenes.Count < 2)
            {
                throw new BuildFailedException("Title, Game 씬이 빌드 설정에 없다. 먼저 Build All Scenes를 실행하세요.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(WindowsOutput));
            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = WindowsOutput,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log("[BuildTools] 결과 " + summary.result
                + ", 크기 " + (summary.totalSize / (1024f * 1024f)).ToString("F1") + " MB"
                + ", 시간 " + summary.totalTime.TotalSeconds.ToString("F0") + "초"
                + ", 경고 " + summary.totalWarnings + ", 오류 " + summary.totalErrors
                + ", 출력 " + Path.GetFullPath(WindowsOutput));
            if (summary.result != BuildResult.Succeeded)
            {
                throw new BuildFailedException("Windows 빌드 실패: " + summary.result);
            }
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.productName = "Last Gamble";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.usePlayerLog = true;
        }
    }
}
