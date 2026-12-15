using System.Collections.Generic;
using System.IO;
using LastDescent.Audio;
using UnityEditor;
using UnityEngine;

namespace LastDescent.EditorTemp
{
    /// <summary>
    /// Batchmode: wires the CC0 clips in Assets/_Project/Audio into the game's audio data.
    /// SFX files are named "&lt;SoundId&gt;_&lt;n&gt;.ogg" (all variations of a cue), music "Music_&lt;Mood&gt;.mp3".
    /// Sets import settings, fills every SoundCue (Data/Audio/SFX_&lt;SoundId&gt;) and the SoundLibrary, maps music moods,
    /// and moves the AudioService prefab to Resources/Audio (the MAYA TEMPLE map spawns it).
    /// Run: -executeMethod LastDescent.EditorTemp.AudioSetup.Run  (result in Logs/ld-result-audio.txt)
    /// </summary>
    public static class AudioSetup
    {
        private const string Sfx = "Assets/_Project/Audio/SFX";
        private const string Music = "Assets/_Project/Audio/Music";
        private const string Data = "Assets/_Project/Data/Audio";
        private const string OldPrefab = "Assets/_Project/Prefabs/Audio/AudioService.prefab";
        private const string NewPrefab = "Assets/_Project/Resources/Audio/AudioService.prefab";

        // Heard the same anywhere (UI, jingles, the local player's own feedback).
        private static readonly HashSet<SoundId> Flat = new()
        {
            SoundId.ShardCollect, SoundId.BossRoar, SoundId.GateSlam, SoundId.Victory, SoundId.Defeat, SoundId.UiClick,
            SoundId.Coin, SoundId.Buy, SoundId.OrbCollect, SoundId.Message, SoundId.Error, SoundId.PlayerHurt,
            SoundId.Revive, SoundId.PlayerDown,
        };

        private static readonly HashSet<SoundId> Jingles = new()
        {
            SoundId.ShardCollect, SoundId.Victory, SoundId.Defeat, SoundId.Revive, SoundId.PlayerDown, SoundId.OrbCollect,
        };

        public static void Run()
        {
            var log = new List<string>();
            try
            {
                AssetDatabase.Refresh();
                int clips = ImportSettings();
                log.Add($"clips {clips}");
                var byCue = ClipsByCue();
                var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>($"{Data}/SoundLibrary.asset");
                library.Entries.Clear();
                foreach (SoundId id in System.Enum.GetValues(typeof(SoundId)))
                {
                    if (id == SoundId.None) continue;
                    string path = $"{Data}/SFX_{id}.asset";
                    var cue = AssetDatabase.LoadAssetAtPath<SoundCue>(path);
                    if (!cue) { cue = ScriptableObject.CreateInstance<SoundCue>(); AssetDatabase.CreateAsset(cue, path); }
                    byCue.TryGetValue(id.ToString(), out var list);
                    Configure(cue, id, list ?? new List<AudioClip>());
                    library.Entries.Add(new SoundLibrary.Entry { Id = id, Cue = cue });
                    log.Add($"{id}: {(list == null ? 0 : list.Count)} clips");
                }
                EditorUtility.SetDirty(library);
                MapMusic(log);
                MovePrefab(log);
                AssetDatabase.SaveAssets();
                log.Insert(0, "OK");
            }
            catch (System.Exception e)
            {
                log.Insert(0, "Exception " + e);
            }
            File.WriteAllLines("Logs/ld-result-audio.txt", log);
        }

        private static int ImportSettings()
        {
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Sfx, Music }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                bool music = path.StartsWith(Music);
                importer.forceToMono = !music;
                importer.loadInBackground = music;
                var s = importer.defaultSampleSettings;
                s.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = music ? 0.45f : 0.5f;
                s.preloadAudioData = !music;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
                n++;
            }
            return n;
        }

        private static Dictionary<string, List<AudioClip>> ClipsByCue()
        {
            var map = new Dictionary<string, List<AudioClip>>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Sfx }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                int cut = name.LastIndexOf('_');
                if (cut <= 0) continue;
                string cue = name.Substring(0, cut);
                if (!map.TryGetValue(cue, out var list)) map[cue] = list = new List<AudioClip>();
                list.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
            }
            foreach (var list in map.Values) list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return map;
        }

        private static void Configure(SoundCue cue, SoundId id, List<AudioClip> clips)
        {
            var so = new SerializedObject(cue);
            var arr = so.FindProperty("_clips");
            arr.arraySize = clips.Count;
            for (int i = 0; i < clips.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];

            float volume = id switch
            {
                SoundId.UiClick => 0.45f, SoundId.Footstep => 0.3f, SoundId.Shoot => 0.4f, SoundId.ShootHeavy => 0.5f,
                SoundId.Swing => 0.55f, SoundId.Hit => 0.55f, SoundId.Coin => 0.45f, SoundId.Use => 0.6f,
                SoundId.Message => 0.4f, SoundId.Magic => 0.5f, SoundId.EnemyDeath => 0.6f,
                _ => 0.8f,
            };
            float cooldown = id switch
            {
                SoundId.Shoot or SoundId.ShootHeavy => 0.06f, SoundId.Swing => 0.08f, SoundId.Hit => 0.05f,
                SoundId.Coin => 0.06f, SoundId.EnemyDeath => 0.06f, SoundId.Magic => 0.15f, SoundId.Heal => 0.2f,
                SoundId.PlayerHurt => 0.25f, SoundId.Message => 0.3f, SoundId.Footstep => 0.12f,
                SoundId.Victory or SoundId.Defeat or SoundId.BossRoar => 2f, SoundId.Explosion => 0.08f,
                _ => 0.1f,
            };
            bool jingle = Jingles.Contains(id);
            so.FindProperty("_volume").vector2Value = new Vector2(volume * 0.9f, volume);
            so.FindProperty("_pitch").vector2Value = jingle ? Vector2.one : new Vector2(0.94f, 1.06f);
            so.FindProperty("_spatial").boolValue = !Flat.Contains(id);
            // The camera sits 10 units in front of the 2D world: full volume on screen, fading out past it.
            so.FindProperty("_minDistance").floatValue = 13f;
            so.FindProperty("_maxDistance").floatValue = 30f;
            so.FindProperty("_cooldown").floatValue = cooldown;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cue);
        }

        private static void MapMusic(List<string> log)
        {
            var music = AssetDatabase.LoadAssetAtPath<MusicLibrary>($"{Data}/MusicLibrary.asset");
            AudioClip Clip(string mood) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Music}/Music_{mood}.mp3");
            var plan = new Dictionary<MusicTrack, (AudioClip clip, float volume)>
            {
                [MusicTrack.Lobby] = (Clip("Lobby"), 0.45f),
                [MusicTrack.Combat] = (Clip("Combat"), 0.4f),
                [MusicTrack.Tension] = (Clip("Tension"), 0.4f),
                [MusicTrack.Calm] = (Clip("Calm"), 0.4f),
                [MusicTrack.Boss] = (Clip("Boss"), 0.45f),
                [MusicTrack.Victory] = (Clip("Calm"), 0.45f),
                [MusicTrack.Defeat] = (null, 0f), // the defeat jingle, then quiet
                [MusicTrack.Puzzle] = (Clip("Tension"), 0.35f),
            };
            music.Entries.Clear();
            foreach (var kv in plan)
            {
                music.Entries.Add(new MusicLibrary.Entry { Track = kv.Key, Clip = kv.Value.clip, Volume = kv.Value.volume });
                log.Add($"music {kv.Key}: {(kv.Value.clip ? kv.Value.clip.name : "-")}");
            }
            EditorUtility.SetDirty(music);
        }

        private static void MovePrefab(List<string> log)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(NewPrefab)) { log.Add("prefab already in Resources"); return; }
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Resources/Audio"))
                AssetDatabase.CreateFolder("Assets/_Project/Resources", "Audio");
            string error = AssetDatabase.MoveAsset(OldPrefab, NewPrefab);
            log.Add(string.IsNullOrEmpty(error) ? "prefab moved to Resources/Audio" : "prefab move failed: " + error);
        }
    }
}
