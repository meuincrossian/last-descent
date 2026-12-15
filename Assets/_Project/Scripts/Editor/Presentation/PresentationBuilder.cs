using System.IO;
using LastDescent.Audio;
using LastDescent.CameraSystem;
using LastDescent.Core;
using LastDescent.FX;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// Builds every Presentation asset from code (idempotent): CameraRig prefab, post-process
    /// Volume profiles, FX materials + particle prefabs + catalog, damage numbers, hit-stop settings,
    /// PresentationFX prefab, SoundCues, sound/music libraries and the AudioService prefab.
    /// Never touches scenes. Existing SoundCue clips and music clips are preserved.
    /// <c>-executeMethod LastDescent.EditorTools.PresentationBuilder.Build</c>
    /// </summary>
    public static class PresentationBuilder
    {
        private const string DataFx = "Assets/_Project/Data/FX";
        private const string DataAudio = "Assets/_Project/Data/Audio";
        private const string PrefabCam = "Assets/_Project/Prefabs/CameraSystem";
        private const string PrefabFx = "Assets/_Project/Prefabs/FX";
        private const string PrefabAudio = "Assets/_Project/Prefabs/Audio";

        /// <summary>CameraRig prefab path.</summary>
        public const string CameraRigPath = PrefabCam + "/CameraRig.prefab";
        /// <summary>PresentationFX prefab path.</summary>
        public const string PresentationFxPath = PrefabFx + "/PresentationFX.prefab";
        /// <summary>AudioService prefab path.</summary>
        public const string AudioServicePath = "Assets/_Project/Resources/Audio/AudioService.prefab"; // Resources: MAYA TEMPLE spawns it

        /// <summary>Build everything.</summary>
        [MenuItem("LastDescent/Build/Presentation")]
        public static void Build()
        {
            foreach (var f in new[] { DataFx, DataAudio, PrefabCam, PrefabFx, PrefabAudio }) EnsureFolder(f);

            var catalog = BuildFxCatalog();
            var dmgSettings = LoadOrCreate<DamageNumberSettings>(DataFx + "/DamageNumberSettings.asset");
            var hitStop = LoadOrCreate<HitStopSettings>(DataFx + "/HitStopSettings.asset");
            var globalProfile = BuildGlobalProfile();
            var lowHealthProfile = BuildLowHealthProfile();
            var damageNumber = BuildDamageNumberPrefab();
            BuildPresentationFx(catalog, dmgSettings, hitStop, damageNumber, globalProfile, lowHealthProfile);
            BuildCameraRig();
            var library = BuildSoundLibrary();
            var music = BuildMusicLibrary();
            BuildAudioService(library, music);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LD] PresentationBuilder: done.");
        }

        // ---------------------------------------------------------------- Camera

        /// <summary>Half the visible height in world units (608 px / 32 PPU / 2).</summary>
        private const float ViewSize = 9.5f;

        private static void BuildCameraRig()
        {
            var root = new GameObject("CameraRig");

            // Main Camera: brain + URP + pixel perfect. 32 PPU at 1080x608 → orthographic size 9.5: a whole 17x17 room fits on screen.
            var camGo = Child(root, "Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.localPosition = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = ViewSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1000f;
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            var ppc = camGo.AddComponent<PixelPerfectCamera>();
            ppc.assetsPPU = 32;
            ppc.refResolutionX = 1080;
            ppc.refResolutionY = 608;
            ppc.gridSnapping = PixelPerfectCamera.GridSnapping.None; // snapping makes a following camera shake
            ppc.cropFrame = PixelPerfectCamera.CropFrame.None;
            var brain = camGo.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.6f);
            camGo.AddComponent<AudioListener>();

            // Target group + aim lead.
            var groupGo = Child(root, "Target Group");
            var group = groupGo.AddComponent<CinemachineTargetGroup>();
            var aimLead = Child(root, "Aim Lead").transform;

            // Gameplay camera.
            var gameplayGo = Child(root, "CM Gameplay");
            var gameplay = MakeCinemachineCamera(gameplayGo, 10);
            var composer = gameplayGo.AddComponent<CinemachinePositionComposer>();
            composer.CameraDistance = 10f;
            composer.Damping = new Vector3(0.15f, 0.15f, 0f); // locked onto the player
            var comp = composer.Composition;
            comp.ScreenPosition = Vector2.zero;
            comp.DeadZone.Enabled = false;
            comp.DeadZone.Size = new Vector2(0.12f, 0.12f);
            comp.HardLimits.Enabled = false;
            comp.HardLimits.Size = new Vector2(0.7f, 0.7f);
            composer.Composition = comp;
            var confiner = gameplayGo.AddComponent<CinemachineConfiner2D>();
            confiner.Damping = 0.3f;
            confiner.enabled = false; // room confining switched off: it made the camera jump between zones
            AddCameraExtensions(gameplayGo);

            // Focus (cutscene) camera.
            var focusGo = Child(root, "CM Focus");
            var focus = MakeCinemachineCamera(focusGo, -10);
            var focusComposer = focusGo.AddComponent<CinemachinePositionComposer>();
            focusComposer.CameraDistance = 10f;
            focusComposer.Damping = new Vector3(0.4f, 0.4f, 0f);
            AddCameraExtensions(focusGo);

            // Behaviours on the root.
            var follow = root.AddComponent<CameraFollowTarget>();
            Set(follow, "_gameplayCamera", gameplay);
            Set(follow, "_group", group);
            Set(follow, "_aimLead", aimLead);

            var roomConfiner = root.AddComponent<RoomConfiner>();
            Set(roomConfiner, "_confiner", confiner);

            var source = root.AddComponent<CinemachineImpulseSource>();
            source.ImpulseDefinition.ImpulseChannel = 1;
            source.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            source.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            source.ImpulseDefinition.ImpulseDuration = 0.25f;
            var shaker = root.AddComponent<CameraShaker>();
            Set(shaker, "_source", source);
            Set(shaker, "_listener", camGo.transform);

            var director = root.AddComponent<CameraDirector>();
            Set(director, "_brain", brain);
            Set(director, "_focusCamera", focus);

            SavePrefab(root, CameraRigPath);
        }

        private static CinemachineCamera MakeCinemachineCamera(GameObject go, int priority)
        {
            go.transform.localPosition = new Vector3(0f, 0f, -10f);
            var vcam = go.AddComponent<CinemachineCamera>();
            vcam.Priority = priority;
            var lens = vcam.Lens;
            lens.OrthographicSize = ViewSize;
            lens.NearClipPlane = 0.3f;
            lens.FarClipPlane = 1000f;
            vcam.Lens = lens;
            return vcam;
        }

        private static void AddCameraExtensions(GameObject go)
        {
            var listener = go.AddComponent<CinemachineImpulseListener>();
            listener.ChannelMask = 1;
            listener.Gain = 1f;
            listener.Use2DDistance = true;
            go.AddComponent<CinemachinePixelPerfect>();
        }

        // ---------------------------------------------------------------- Post-processing

        private static VolumeProfile BuildGlobalProfile()
        {
            var profile = LoadOrCreate<VolumeProfile>(DataFx + "/PostFX_Global.asset");
            var bloom = GetOrAdd<Bloom>(profile);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.92f, 0.8f));
            var vignette = GetOrAdd<Vignette>(profile);
            vignette.color.Override(new Color(0.05f, 0.02f, 0.08f));
            vignette.intensity.Override(0.35f);
            vignette.smoothness.Override(0.45f);
            var grain = GetOrAdd<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.15f);
            grain.response.Override(0.8f);
            var color = GetOrAdd<ColorAdjustments>(profile);
            color.contrast.Override(12f);
            color.saturation.Override(-12f);
            color.colorFilter.Override(new Color(0.95f, 0.93f, 1f));
            color.postExposure.Override(0f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static VolumeProfile BuildLowHealthProfile()
        {
            var profile = LoadOrCreate<VolumeProfile>(DataFx + "/PostFX_LowHealth.asset");
            var vignette = GetOrAdd<Vignette>(profile);
            vignette.color.Override(new Color(0.75f, 0.03f, 0.03f));
            vignette.intensity.Override(0.5f);
            vignette.smoothness.Override(0.6f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T existing)) return existing;
            var c = profile.Add<T>();
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // ---------------------------------------------------------------- FX

        private struct ParticleSpec
        {
            public FXType Type;
            public bool Additive;
            public Color ColorA, ColorB;
            public Vector2 Lifetime, Speed, Size;
            public int Count;
            public float Gravity;
            public float ConeAngle;   // > 0 = directional cone along +X
            public float Radius;      // circle radius
            public Vector2 Box;       // > 0 = box emitter
            public bool Grow;
        }

        private static readonly ParticleSpec[] Specs =
        {
            new() { Type = FXType.HitSpark, Additive = true, ColorA = new Color(1f, 0.95f, 0.7f), ColorB = new Color(1f, 0.55f, 0.15f),
                Lifetime = new(0.12f, 0.28f), Speed = new(4f, 8f), Size = new(0.06f, 0.12f), Count = 10, ConeAngle = 35f },
            new() { Type = FXType.EnemyDeathPuff, ColorA = new Color(0.45f, 0.4f, 0.5f, 0.9f), ColorB = new Color(0.25f, 0.2f, 0.3f, 0.8f),
                Lifetime = new(0.4f, 0.7f), Speed = new(0.5f, 2f), Size = new(0.25f, 0.5f), Count = 14, Radius = 0.3f, Grow = true },
            new() { Type = FXType.DodgeDust, ColorA = new Color(0.6f, 0.52f, 0.42f, 0.8f), ColorB = new Color(0.45f, 0.4f, 0.35f, 0.6f),
                Lifetime = new(0.3f, 0.5f), Speed = new(0.3f, 1.2f), Size = new(0.12f, 0.25f), Count = 8, Radius = 0.2f, Grow = true },
            new() { Type = FXType.GoldSparkle, Additive = true, ColorA = new Color(1f, 0.9f, 0.35f), ColorB = new Color(1f, 0.7f, 0.1f),
                Lifetime = new(0.4f, 0.8f), Speed = new(0.5f, 1.5f), Size = new(0.05f, 0.1f), Count = 12, Radius = 0.25f, Gravity = -0.2f },
            new() { Type = FXType.ShardGlow, Additive = true, ColorA = new Color(0.4f, 0.9f, 1f), ColorB = new Color(0.6f, 0.5f, 1f),
                Lifetime = new(0.8f, 1.2f), Speed = new(0.2f, 0.8f), Size = new(0.08f, 0.16f), Count = 20, Radius = 0.4f, Gravity = -0.1f },
            new() { Type = FXType.RuneGlyphs, Additive = true, ColorA = new Color(0.3f, 1f, 0.8f), ColorB = new Color(1f, 0.85f, 0.4f),
                Lifetime = new(1f, 1.6f), Speed = new(0.3f, 0.9f), Size = new(0.12f, 0.2f), Count = 10, Radius = 0.6f, Gravity = -0.15f },
            new() { Type = FXType.DustFall, ColorA = new Color(0.7f, 0.65f, 0.55f, 0.8f), ColorB = new Color(0.5f, 0.45f, 0.4f, 0.6f),
                Lifetime = new(1.2f, 2f), Speed = new(0f, 0.3f), Size = new(0.05f, 0.12f), Count = 40, Box = new(12f, 0.5f), Gravity = 0.4f },
            new() { Type = FXType.Explosion, Additive = true, ColorA = new Color(1f, 0.8f, 0.3f), ColorB = new Color(1f, 0.3f, 0.1f),
                Lifetime = new(0.3f, 0.6f), Speed = new(3f, 7f), Size = new(0.15f, 0.35f), Count = 30, Radius = 0.3f },
        };

        private static FXCatalog BuildFxCatalog()
        {
            var additive = MaterialAt(DataFx + "/FX_Additive.mat", "LastDescent/FX/ParticleAdditive");
            var alpha = MaterialAt(DataFx + "/FX_Alpha.mat", "Universal Render Pipeline/2D/Sprite-Unlit-Default");
            var flash = MaterialAt(DataFx + "/FX_SpriteFlash.mat", "LastDescent/FX/SpriteFlash");

            var catalog = LoadOrCreate<FXCatalog>(DataFx + "/FXCatalog.asset");
            catalog.Entries.Clear();
            foreach (var spec in Specs)
            {
                var prefab = BuildParticlePrefab(spec, spec.Additive ? additive : alpha);
                catalog.Entries.Add(new FXCatalog.Entry { Type = spec.Type, Prefab = prefab });
            }
            catalog.FlashMaterial = flash;
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        private static GameObject BuildParticlePrefab(ParticleSpec s, Material material)
        {
            var go = new GameObject("FX_" + s.Type);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.2f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.Lifetime.x, s.Lifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(s.Speed.x, s.Speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(s.Size.x, s.Size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(s.ColorA, s.ColorB);
            main.gravityModifier = s.Gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = Mathf.Max(16, s.Count * 2);
            main.stopAction = ParticleSystemStopAction.Callback;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)s.Count) });

            var shape = ps.shape;
            shape.enabled = true;
            if (s.ConeAngle > 0f)
            {
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = s.ConeAngle;
                shape.radius = 0.05f;
                shape.rotation = new Vector3(0f, 90f, 0f); // cone axis along local +X (hit direction)
            }
            else if (s.Box.x > 0f)
            {
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(s.Box.x, s.Box.y, 0.01f);
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = Mathf.Max(0.01f, s.Radius);
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, s.Grow ? AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f) : AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingLayerName = Layers.SortFX;
            renderer.sortingOrder = 10;

            go.AddComponent<PooledParticle>();
            return SavePrefab(go, $"{PrefabFx}/FX_{s.Type}.prefab");
        }

        private static DamageNumber BuildDamageNumberPrefab()
        {
            var go = new GameObject("DamageNumber");
            var text = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            text.fontSize = 48;
            text.characterSize = 0.05f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontStyle = FontStyle.Bold;
            text.text = "0";
            var mr = go.GetComponent<MeshRenderer>();
            if (font) mr.sharedMaterial = font.material;
            mr.sortingLayerName = Layers.SortOverhead;
            mr.sortingOrder = 50;
            go.AddComponent<DamageNumber>();
            return SavePrefab(go, PrefabFx + "/DamageNumber.prefab").GetComponent<DamageNumber>();
        }

        private static void BuildPresentationFx(FXCatalog catalog, DamageNumberSettings dmg, HitStopSettings hitStop,
            DamageNumber damageNumber, VolumeProfile globalProfile, VolumeProfile lowHealthProfile)
        {
            var root = new GameObject("PresentationFX");
            Set(root.AddComponent<FXSpawner>(), "_catalog", catalog);
            var spawner = root.AddComponent<DamageNumberSpawner>();
            Set(spawner, "_prefab", damageNumber);
            Set(spawner, "_settings", dmg);
            Set(root.AddComponent<HitStopDirector>(), "_settings", hitStop);
            root.AddComponent<DungeonTremor>();

            var globalGo = Child(root, "PostFX Global");
            var global = globalGo.AddComponent<Volume>();
            global.isGlobal = true;
            global.priority = 0f;
            global.sharedProfile = globalProfile;

            var lowGo = Child(root, "PostFX LowHealth");
            var low = lowGo.AddComponent<Volume>();
            low.isGlobal = true;
            low.priority = 10f;
            low.weight = 0f;
            low.sharedProfile = lowHealthProfile;
            Set(lowGo.AddComponent<LowHealthVignette>(), "_volume", low);

            SavePrefab(root, PresentationFxPath);
        }

        // ---------------------------------------------------------------- Audio

        private static SoundLibrary BuildSoundLibrary()
        {
            var library = LoadOrCreate<SoundLibrary>(DataAudio + "/SoundLibrary.asset");
            library.Entries.Clear();
            foreach (SoundId id in System.Enum.GetValues(typeof(SoundId)))
            {
                if (id == SoundId.None) continue;
                string path = $"{DataAudio}/SFX_{id}.asset";
                bool existed = AssetDatabase.LoadAssetAtPath<SoundCue>(path);
                var cue = LoadOrCreate<SoundCue>(path);
                if (!existed) ConfigureNewCue(cue, id);
                library.Entries.Add(new SoundLibrary.Entry { Id = id, Cue = cue });
            }
            EditorUtility.SetDirty(library);
            return library;
        }

        private static void ConfigureNewCue(SoundCue cue, SoundId id)
        {
            var so = new SerializedObject(cue);
            float cooldown = id switch { SoundId.Footstep => 0.12f, SoundId.Hit => 0.04f, SoundId.Coin => 0.05f, SoundId.BossRoar => 1f, _ => 0.05f };
            bool spatial = id is not (SoundId.ShardCollect or SoundId.BossRoar or SoundId.GateSlam);
            so.FindProperty("_cooldown").floatValue = cooldown;
            so.FindProperty("_spatial").boolValue = spatial;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static MusicLibrary BuildMusicLibrary()
        {
            var music = LoadOrCreate<MusicLibrary>(DataAudio + "/MusicLibrary.asset");
            foreach (MusicTrack t in System.Enum.GetValues(typeof(MusicTrack)))
            {
                if (t == MusicTrack.None || music.TryGet(t, out _)) continue;
                music.Entries.Add(new MusicLibrary.Entry { Track = t, Clip = null, Volume = 0.7f });
            }
            EditorUtility.SetDirty(music);
            return music;
        }

        private static void BuildAudioService(SoundLibrary library, MusicLibrary music)
        {
            var root = new GameObject("AudioService");
            Set(root.AddComponent<AudioService>(), "_library", library);
            var musicGo = Child(root, "Music");
            var a = MusicSource(musicGo, "Music A");
            var b = MusicSource(musicGo, "Music B");
            var director = musicGo.AddComponent<MusicDirector>();
            Set(director, "_library", music);
            Set(director, "_sourceA", a);
            Set(director, "_sourceB", b);
            SavePrefab(root, AudioServicePath);
        }

        private static AudioSource MusicSource(GameObject parent, string sourceName)
        {
            var src = Child(parent, sourceName).AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            return src;
        }

        // ---------------------------------------------------------------- Helpers

        private static GameObject Child(GameObject parent, string childName)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        private static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogError($"[LD] {target.GetType().Name}.{field} not found"); return; }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Material MaterialAt(string path, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (!shader) Debug.LogError($"[LD] Shader not found: {shaderName}");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader ? shader : Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader) mat.shader = shader;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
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
