using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastDescent.EditorTools
{
    /// <summary>Batch-mode helper: prints the structure of the map scene so code can be wired to it.</summary>
    public static class SceneInspector
    {
        public static void DumpMap()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/AncientDungeon.unity");
            var sb = new StringBuilder("=== SCENE DUMP ===\n");
            foreach (var root in scene.GetRootGameObjects()) Dump(root.transform, 0, sb);
            Debug.Log(sb.ToString());
        }

        static void Dump(Transform t, int depth, StringBuilder sb)
        {
            if (depth > 3) return;
            var comps = t.GetComponents<Component>();
            sb.Append(new string(' ', depth * 2)).Append(t.name)
              .Append($" [L:{LayerMask.LayerToName(t.gameObject.layer)} tag:{t.tag}] pos={t.position} children={t.childCount} :");
            foreach (var c in comps) if (c && c is not Transform) sb.Append(' ').Append(c.GetType().Name);
            if (t.TryGetComponent<AncientDungeon.RoomController>(out var r))
                sb.Append($" | room id={r.roomId} kind={r.kind} tier={r.tier} enemies={r.enemyCount} doors={r.doors.Length} spawns={r.enemySpawns.Length} spawner={(r.spawner ? r.spawner.name : "-")} bounds={t.GetComponent<BoxCollider2D>().bounds}");
            if (t.TryGetComponent<AncientDungeon.DoorController>(out var d))
                sb.Append($" | door room={d.roomId} corridor={d.corridorId} boss={d.isBoss} side={d.side} closed={d.IsClosed}");
            sb.Append('\n');
            // Do not expand big tile/prop containers
            if (t.childCount > 40 && depth > 0) return;
            foreach (Transform c in t) Dump(c, depth + 1, sb);
        }
    }
}
