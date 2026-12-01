using System.IO;
using LastDescent.Bot;
using LastDescent.Core;
using LastDescent.DebugTools;
using LastDescent.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// Builds the Net/Bot/DebugTools assets from code (idempotent):
    /// NetworkBootstrap.prefab, PlayerSpawner.prefab, BotSettings.asset and, when the Player feature's prefab exists,
    /// the PlayerBot.prefab variant. Does not touch scenes.
    /// </summary>
    public static class NetBuilder
    {
        private const string NetDir = "Assets/_Project/Prefabs/Net";
        private const string BotDir = "Assets/_Project/Prefabs/Bot";
        private const string DataDir = "Assets/_Project/Data/Bot";
        private const string BootstrapPath = NetDir + "/NetworkBootstrap.prefab";
        private const string SpawnerPath = NetDir + "/PlayerSpawner.prefab";
        private const string SettingsPath = DataDir + "/BotSettings.asset";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string BotVariantPath = BotDir + "/PlayerBot.prefab";
        private const string DefaultPrefabsListPath = "Assets/DefaultNetworkPrefabs.asset";

        /// <summary>Build everything. Menu: LastDescent/Build/Net.</summary>
        [MenuItem("LastDescent/Build/Net")]
        public static void Build()
        {
            EnsureFolder(NetDir); EnsureFolder(BotDir); EnsureFolder(DataDir);
            var settings = BuildSettings();
            BuildBootstrap();
            BuildSpawner();
            BuildBotVariant(settings);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LD] NetBuilder done.");
        }

        private static BotSettings BuildSettings()
        {
            var s = AssetDatabase.LoadAssetAtPath<BotSettings>(SettingsPath);
            if (s) return s;
            s = ScriptableObject.CreateInstance<BotSettings>();
            AssetDatabase.CreateAsset(s, SettingsPath);
            return s;
        }

        private static void BuildBootstrap()
        {
            var root = new GameObject("NetworkBootstrap");
            try
            {
                var transport = root.AddComponent<UnityTransport>();
                var nm = root.AddComponent<NetworkManager>();
                nm.NetworkConfig ??= new NetworkConfig();
                var cfg = nm.NetworkConfig;
                cfg.NetworkTransport = transport;
                cfg.TickRate = 30;
                cfg.ConnectionApproval = true;
                cfg.EnableSceneManagement = true;
                cfg.PlayerPrefab = null; // PlayerSpawner spawns players manually.
                var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(DefaultPrefabsListPath);
                cfg.Prefabs.NetworkPrefabsLists.Clear();
                if (list) cfg.Prefabs.NetworkPrefabsLists.Add(list);
                else Debug.LogWarning($"[LD] {DefaultPrefabsListPath} not found; assign the prefab list by hand.");

                root.AddComponent<NetworkBootstrap>();
                root.AddComponent<SessionService>();
                root.AddComponent<NetworkSceneFlow>();
                var overlay = root.AddComponent<DebugOverlay>();
                var boot = root.AddComponent<DebugBoot>();
                SetRef(boot, "_overlay", overlay);

                PrefabUtility.SaveAsPrefabAsset(root, BootstrapPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void BuildSpawner()
        {
            var root = new GameObject("PlayerSpawner");
            try
            {
                root.AddComponent<NetworkObject>();
                var spawner = root.AddComponent<PlayerSpawner>();
                var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                var bot = AssetDatabase.LoadAssetAtPath<GameObject>(BotVariantPath);
                if (player) SetRef(spawner, "_playerPrefab", player);
                if (bot) SetRef(spawner, "_botPrefab", bot);
                PrefabUtility.SaveAsPrefabAsset(root, SpawnerPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void BuildBotVariant(BotSettings settings)
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (!player)
            {
                Debug.Log($"[LD] {PlayerPrefabPath} not found: PlayerBot variant skipped. Re-run LastDescent/Build/Net after the Player feature is merged.");
                return;
            }

            GameObject root;
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(BotVariantPath);
            if (exists) root = PrefabUtility.LoadPrefabContents(BotVariantPath);
            else
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(player);
                root.name = "PlayerBot";
            }

            try
            {
                AddBotComponents(root, settings);
                PrefabUtility.SaveAsPrefabAsset(root, BotVariantPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Recipe that turns a player object into the bot teammate: BotMarker + BotIntent + BotBrain (with settings),
        /// and disables the human PlayerInputReader. Usable on the Player prefab itself if the lead prefers one prefab.
        /// </summary>
        public static void AddBotComponents(GameObject root, BotSettings settings)
        {
            if (!root.GetComponent<NetworkObject>()) Debug.LogWarning("[LD] Bot root has no NetworkObject.", root);
            if (!root.GetComponent<BotMarker>()) root.AddComponent<BotMarker>();
            if (!root.GetComponent<BotIntent>()) root.AddComponent<BotIntent>();
            var brain = root.GetComponent<BotBrain>() ? root.GetComponent<BotBrain>() : root.AddComponent<BotBrain>();
            SetRef(brain, "_settings", settings);
            foreach (var reader in root.GetComponentsInChildren<PlayerInputReader>(true)) reader.enabled = false;
        }

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogError($"[LD] {target.GetType().Name}.{field} not found."); return; }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
