using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu Technopolis > Trailer: opent Space_VRGame met Space_Trailer erbovenop en start Play.
/// De spelscène wordt niet aangepast: de trailer-scène voegt alleen de camera en de recorder toe.
/// </summary>
public static class TrailerMenu
{
    const string GameScene = "Assets/Scenes/Space_VRGame.unity";
    const string TrailerScene = "Assets/Scenes/Space_Trailer.unity";

    [MenuItem("Technopolis/Trailer/Voorbeeld bekijken (niet opnemen)")]
    static void Preview() => Run(false);

    [MenuItem("Technopolis/Trailer/Opnemen naar video (MP4)")]
    static void Record() => Run(true);

    [MenuItem("Technopolis/Trailer/Trailer-scène sluiten")]
    static void Close()
    {
        var scene = SceneManager.GetSceneByPath(TrailerScene);
        if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
    }

    [MenuItem("Technopolis/Trailer/Voorbeeld bekijken (niet opnemen)", true)]
    [MenuItem("Technopolis/Trailer/Opnemen naar video (MP4)", true)]
    static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

    static void Run(bool record)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var game = SceneManager.GetSceneByPath(GameScene);
        if (!game.IsValid() || !game.isLoaded) EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
        var trailer = SceneManager.GetSceneByPath(TrailerScene);
        if (!trailer.IsValid() || !trailer.isLoaded) EditorSceneManager.OpenScene(TrailerScene, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(SceneManager.GetSceneByPath(GameScene));

        SessionState.SetBool(TrailerRecorder.RecordKey, record);
        EditorApplication.isPlaying = true;
    }
}
