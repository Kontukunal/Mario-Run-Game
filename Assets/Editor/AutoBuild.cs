using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Runs the build once, automatically, the first time the project compiles - so
/// the game exists without anyone having to find the menu item. After that,
/// rebuilds are explicit via Mario > Rebuild Game.
/// </summary>
[InitializeOnLoad]
static class AutoBuild
{
    const string ScenePath = "Assets/Scenes/Title.unity";

    static AutoBuild()
    {
        if (File.Exists(ScenePath)) return;

        // Defer: the asset database and script assemblies aren't necessarily
        // ready during the static constructor.
        EditorApplication.delayCall += () =>
        {
            if (File.Exists(ScenePath)) return;

            Debug.Log("[Mario] First run - building the game...");
            GameBuilder.Build();   // leaves the Title scene open
            Debug.Log("[Mario] Ready. Press Play.");
        };
    }
}
