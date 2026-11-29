using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace LastGamble.EditorTools
{
    /// <summary>빌드 설정의 씬 목록을 Title → Game 순서로 맞춘다 (CLAUDE.md 7장: 씬은 2개).</summary>
    internal static class BuildSettingsUtil
    {
        public const string TitleScenePath = "Assets/Scenes/Title.unity";

        public static void EnsureScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            foreach (string path in new[] { TitleScenePath, GameSceneBuilder.ScenePath })
            {
                if (File.Exists(path))
                {
                    scenes.Add(new EditorBuildSettingsScene(path, true));
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
