using UnityEditor;
namespace LastDescent.EditorTemp
{
    /// <summary>One-shot: leaves play mode once after a domain reload, then disarms itself.</summary>
    [InitializeOnLoad]
    internal static class StopPlay
    {
        static StopPlay()
        {
            if (!System.IO.File.Exists("Logs/ld-stopplay.txt")) return;
            System.IO.File.Delete("Logs/ld-stopplay.txt");
            EditorApplication.delayCall += () => { if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode(); };
        }
    }
}
