using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace LastGamble.EditorTools
{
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
