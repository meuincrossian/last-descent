using System.IO;
using System.Reflection;
using AncientDungeon;
using LastDescent.Core;
using LastDescent.Player;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// Builds every Player-feature asset from code (idempotent): weapon / grenade / potion definitions, movement
    /// settings and an item database under <c>Assets/_Project/Data/Player/</c>, and the Player, projectile, FX,
    /// grenade and pickup prefabs under <c>Assets/_Project/Prefabs/Player/</c>.
    /// Run: <c>-executeMethod LastDescent.EditorTools.PlayerBuilder.Build -quit</c>.
    /// </summary>
    public static class PlayerBuilder
    {
        private const string DataDir = "Assets/_Project/Data/Player";
        private const string SpriteDir = DataDir + "/Sprites";
        private const string WeaponDir = DataDir + "/Weapons";
        private const string PrefabDir = "Assets/_Project/Prefabs/Player";
        private const string FxDir = PrefabDir + "/FX";
        private const string ProjectileDir = PrefabDir + "/Projectiles";
        private const string PickupDir = PrefabDir + "/Pickups";

        private const string InputActionsPath = "Assets/_Project/Input/LastDescent.inputactions";
        private const string RoleRewardsPng = "Assets/LastDescentLobby/Sprites/Role_Rewards.png";
        private const string BlasterPng = "Assets/LastDescentAnimations/Sprites/Blaster_Pickup.png";
        private const string HunterA = "Assets/LastDescentLobby/Sprites/Hunter_A.png";
        private const string HunterB = "Assets/LastDescentLobby/Sprites/Hunter_B.png";
        private const string AttackerController = "Assets/LastDescentAnimations/Generated/Attacker/Attacker.controller";
        private const string BlasterController = "Assets/LastDescentAnimations/Generated/Attacker_Blaster/Attacker_Blaster.controller";
        private const string DefenderController = "Assets/LastDescentAnimations/Generated/Defender/Defender.controller";
        private const string AttackerPackPrefab = "Assets/LastDescentCharacterPack/Prefabs/Attacker.prefab";

        /// <summary>Path of the generated player prefab.</summary>
        public const string PlayerPrefabPath = PrefabDir + "/Player.prefab";

        /// <summary>Networked prefabs the lead must register in the NetworkManager prefab list.</summary>
        public static readonly string[] NetworkPrefabPaths =
        {
            PlayerPrefabPath,
            PickupDir + "/WeaponPickup.prefab",
            PickupDir + "/GoldPickup.prefab",
            PickupDir + "/ScrapPickup.prefab",
            PickupDir + "/EnergyPickup.prefab",
            PickupDir + "/HealPickup.prefab",
        };

        private sealed class Sprites
        {
            public Sprite Bullet, Pellet, Arrow, Cannonball, Slash, Spark, Explosion, Grenade;
            public Sprite Coin, Scrap, Energy, Heart, Sword, Dagger, Potion, Bow;
            public Sprite Pistol, Shotgun, Rifle, Cannon, Bomb;
        }

        /// <summary>(Re)create every asset and prefab of the Player feature.</summary>
        [MenuItem("LastDescent/Build/Player")]
        public static void Build()
        {
            foreach (var dir in new[] { DataDir, SpriteDir, WeaponDir, PrefabDir, FxDir, ProjectileDir, PickupDir })
                Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();

            var s = BuildSprites();

            // FX
            var slashFx = BuildFx("SlashFx", s.Slash, new Color(1f, 1f, 1f, 0.9f), 0.14f, 1.15f, 1f);
            var impactFx = BuildFx("ImpactFx", s.Spark, new Color(1f, 0.9f, 0.6f), 0.12f, 1.6f, 0.5f);
            var explosionFx = BuildFx("ExplosionFx", s.Explosion, new Color(1f, 0.6f, 0.2f), 0.35f, 1.25f, 0.5f);

            // Projectiles
            var bullet = BuildProjectile("Bullet", s.Bullet, 0.12f, impactFx, null);
            var pellet = BuildProjectile("Pellet", s.Pellet, 0.1f, impactFx, null);
            var arrow = BuildProjectile("Arrow", s.Arrow, 0.1f, impactFx, null);
            var cannonball = BuildProjectile("Cannonball", s.Cannonball, 0.25f, impactFx, explosionFx);
            var grenadePrefab = BuildGrenadePrefab(s.Grenade, explosionFx);

            // Data
            var movement = LoadOrCreate<PlayerMovementSettings>($"{DataDir}/PlayerMovement.asset");

            var sword = Melee("Sword", "Sword", "Kiếm — balanced melee weapon both players start with.", s.Sword, 0, Rarity.Common,
                damage: 12f, rate: 2.5f, range: 1.6f, knock: 4f, crit: 0.1f, arc: 120f, aim: 6f, fx: slashFx);
            var dagger = Melee("Dagger", "Dagger", "Dao — the Defender's quick, weak melee weapon.", s.Dagger, 0, Rarity.Common,
                damage: 6f, rate: 3f, range: 1.2f, knock: 2f, crit: 0.1f, arc: 90f, aim: 5f, fx: slashFx);
            var pistol = Gun("Pistol", "Pistol", "Súng lục — free, reliable sidearm.", s.Pistol, 30, Rarity.Common,
                damage: 5f, rate: 4f, cost: 0, range: 12f, knock: 1f, crit: 0.1f, speed: 16f, pellets: 1, spread: 0f, jitter: 3f,
                splash: 0f, shake: 0f, projectile: bullet);
            var shotgun = Gun("Shotgun", "Shotgun", "Five pellets in a wide fan.", s.Shotgun, 60, Rarity.Rare,
                damage: 4f, rate: 1.4f, cost: 3, range: 7f, knock: 3f, crit: 0.05f, speed: 15f, pellets: 5, spread: 30f, jitter: 4f,
                splash: 0f, shake: 0.15f, projectile: pellet);
            var rifle = Gun("Rifle", "Rifle", "Súng trường — fast automatic fire.", s.Rifle, 70, Rarity.Rare,
                damage: 4f, rate: 9f, cost: 1, range: 14f, knock: 0.5f, crit: 0.08f, speed: 22f, pellets: 1, spread: 0f, jitter: 5f,
                splash: 0f, shake: 0f, projectile: bullet);
            var bow = Gun("Bow", "Bow", "Cung — slow, accurate, high crit chance.", s.Bow, 45, Rarity.Common,
                damage: 14f, rate: 1.5f, cost: 0, range: 13f, knock: 3f, crit: 0.2f, speed: 18f, pellets: 1, spread: 0f, jitter: 1f,
                splash: 0f, shake: 0f, projectile: arrow);
            var cannon = Gun("Cannon", "Cannon", "Pháo — heavy shell that explodes on impact.", s.Cannon, 90, Rarity.Epic,
                damage: 30f, rate: 0.7f, cost: 6, range: 10f, knock: 8f, crit: 0.05f, speed: 10f, pellets: 1, spread: 0f, jitter: 1f,
                splash: 1.8f, shake: 0.4f, projectile: cannonball);

            var bomb = LoadOrCreate<GrenadeDefinition>($"{DataDir}/Grenade_Bomb.asset");
            SetItem(bomb, "Bomb", "Bomb", "Bom — thrown with R, explodes in an area.", s.Bomb, 25, Rarity.Common);
            Set(bomb, "_prefab", grenadePrefab);

            var potion = LoadOrCreate<PotionDefinition>($"{DataDir}/Potion_Health.asset");
            SetItem(potion, "HealthPotion", "Health Potion", "Bình máu — heals 50% of max HP. Only one can be carried.", s.Potion, 25, Rarity.Common);
            Set(potion, "_healFraction", 0.5f);

            var db = LoadOrCreate<ItemDatabase>($"{DataDir}/PlayerItemDatabase.asset");
            foreach (ItemDefinition item in new ItemDefinition[] { sword, dagger, pistol, shotgun, rifle, bow, cannon, bomb, potion })
                db.Register(item);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();

            // Networked pickups
            var weaponPickup = BuildPickup<WeaponPickup>("WeaponPickup", s.Sword, 0.45f, p =>
            {
                Set(p, "_weapon", pistol);
                Set(p, "_itemDatabase", db);
                Set(p, "_icon", p.GetComponentInChildren<SpriteRenderer>());
            });
            BuildPickup<CurrencyPickup>("GoldPickup", s.Coin, 0.25f, p => { Set(p, "_currency", (int)Currency.Gold); Set(p, "_amount", 5); });
            BuildPickup<CurrencyPickup>("ScrapPickup", s.Scrap, 0.25f, p => { Set(p, "_currency", (int)Currency.Scrap); Set(p, "_amount", 3); });
            BuildPickup<EnergyPickup>("EnergyPickup", s.Energy, 0.25f, p => Set(p, "_amount", 15));
            BuildPickup<HealPickup>("HealPickup", s.Heart, 0.3f, p => Set(p, "_healFraction", 0.15f));

            BuildPlayer(movement, db, sword, dagger, pistol, potion, bomb, weaponPickup);

            AssetDatabase.SaveAssets();
            foreach (var path in NetworkPrefabPaths) StampNetworkObjectHash(path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LD] PlayerBuilder: done.");
        }

        // ---- sprites ------------------------------------------------------------------------

        private static Sprites BuildSprites()
        {
            var gold = new Color(1f, 0.82f, 0.25f);
            var s = new Sprites
            {
                Bullet = PlayerSpriteFactory.Procedural(SpriteDir, "bullet", 8, 4, PlayerSpriteFactory.Capsule(8, 4, new Color(1f, 0.95f, 0.6f), Color.white)),
                Pellet = PlayerSpriteFactory.Procedural(SpriteDir, "pellet", 4, 4, PlayerSpriteFactory.Circle(4, new Color(1f, 0.8f, 0.4f), new Color(1f, 0.6f, 0.2f))),
                Arrow = PlayerSpriteFactory.Procedural(SpriteDir, "arrow", 14, 3, PlayerSpriteFactory.Capsule(14, 3, new Color(0.6f, 0.45f, 0.3f), new Color(0.85f, 0.85f, 0.9f))),
                Cannonball = PlayerSpriteFactory.Procedural(SpriteDir, "cannonball", 10, 10, PlayerSpriteFactory.Circle(10, new Color(0.25f, 0.25f, 0.3f), Color.black)),
                Slash = PlayerSpriteFactory.Procedural(SpriteDir, "slash", 32, 32, PlayerSpriteFactory.Slash(32, Color.white)),
                Spark = PlayerSpriteFactory.Procedural(SpriteDir, "spark", 8, 8, PlayerSpriteFactory.Diamond(8, Color.white, new Color(1f, 0.9f, 0.5f))),
                Explosion = PlayerSpriteFactory.Procedural(SpriteDir, "explosion", 32, 32, PlayerSpriteFactory.Ring(32, Color.white, 5f)),
                Grenade = PlayerSpriteFactory.Procedural(SpriteDir, "grenade", 9, 9, PlayerSpriteFactory.Circle(9, new Color(0.3f, 0.35f, 0.3f), Color.black)),
                Coin = PlayerSpriteFactory.Procedural(SpriteDir, "coin", 8, 8, PlayerSpriteFactory.Circle(8, gold, new Color(0.7f, 0.5f, 0.1f))),
                Scrap = PlayerSpriteFactory.Procedural(SpriteDir, "scrap", 8, 8, PlayerSpriteFactory.Box(8, new Color(0.6f, 0.62f, 0.65f), new Color(0.35f, 0.35f, 0.4f))),
                Energy = PlayerSpriteFactory.Procedural(SpriteDir, "energy", 8, 10, PlayerSpriteFactory.Diamond(10, new Color(0.3f, 0.7f, 1f), new Color(0.7f, 0.95f, 1f))),
                Heart = PlayerSpriteFactory.Procedural(SpriteDir, "heart", 10, 10, PlayerSpriteFactory.Heart(10, new Color(0.9f, 0.15f, 0.2f))),
                Bow = PlayerSpriteFactory.Procedural(SpriteDir, "icon_bow", 24, 24, PlayerSpriteFactory.Bow(24, new Color(0.55f, 0.35f, 0.2f), new Color(0.9f, 0.9f, 0.85f))),
            };
            // Icons cut from the pack sheets (Role_Rewards is 4×2 cells of 72 px; bottom row: armor, sword, bag, potion).
            s.Sword = PlayerSpriteFactory.Crop(SpriteDir, "icon_sword", RoleRewardsPng, new RectInt(72, 72, 72, 72), Color.white, 72f);
            s.Dagger = PlayerSpriteFactory.Crop(SpriteDir, "icon_dagger", RoleRewardsPng, new RectInt(72, 72, 72, 72), new Color(0.75f, 0.8f, 0.9f), 96f);
            s.Potion = PlayerSpriteFactory.Crop(SpriteDir, "icon_potion", RoleRewardsPng, new RectInt(216, 72, 72, 72), Color.white, 72f);
            s.Bomb = PlayerSpriteFactory.Crop(SpriteDir, "icon_bomb", RoleRewardsPng, new RectInt(144, 72, 72, 72), new Color(0.6f, 0.6f, 0.6f), 72f);
            var full = new RectInt(0, 0, 72, 72);
            s.Pistol = PlayerSpriteFactory.Crop(SpriteDir, "icon_pistol", BlasterPng, full, Color.white, 96f);
            s.Shotgun = PlayerSpriteFactory.Crop(SpriteDir, "icon_shotgun", BlasterPng, full, new Color(1f, 0.75f, 0.55f), 72f);
            s.Rifle = PlayerSpriteFactory.Crop(SpriteDir, "icon_rifle", BlasterPng, full, new Color(0.6f, 0.85f, 1f), 72f);
            s.Cannon = PlayerSpriteFactory.Crop(SpriteDir, "icon_cannon", BlasterPng, full, new Color(0.55f, 0.55f, 0.6f), 56f);
            return s;
        }

        // ---- data ---------------------------------------------------------------------------

        private static MeleeWeaponDefinition Melee(string file, string displayName, string desc, Sprite icon, int price, Rarity rarity,
            float damage, float rate, float range, float knock, float crit, float arc, float aim, GameObject fx)
        {
            var d = LoadOrCreate<MeleeWeaponDefinition>($"{WeaponDir}/Melee_{file}.asset");
            SetItem(d, file, displayName, desc, icon, price, rarity);
            SetWeapon(d, damage, rate, 0, range, knock, crit, aim, 0f);
            Set(d, "_arcDegrees", arc);
            Set(d, "_slashFx", fx);
            return d;
        }

        private static GunWeaponDefinition Gun(string file, string displayName, string desc, Sprite icon, int price, Rarity rarity,
            float damage, float rate, int cost, float range, float knock, float crit, float speed, int pellets, float spread,
            float jitter, float splash, float shake, Projectile projectile)
        {
            var d = LoadOrCreate<GunWeaponDefinition>($"{WeaponDir}/Gun_{file}.asset");
            SetItem(d, file, displayName, desc, icon, price, rarity);
            SetWeapon(d, damage, rate, cost, range, knock, crit, range * 0.8f, shake);
            Set(d, "_projectilePrefab", projectile);
            Set(d, "_projectileSpeed", speed);
            Set(d, "_pellets", pellets);
            Set(d, "_spreadDegrees", spread);
            Set(d, "_jitterDegrees", jitter);
            Set(d, "_splashRadius", splash);
            return d;
        }

        private static void SetWeapon(WeaponDefinition d, float damage, float rate, int cost, float range, float knock,
            float crit, float aimRange, float shake)
        {
            Set(d, "_damage", damage);
            Set(d, "_fireRate", rate);
            Set(d, "_energyCost", cost);
            Set(d, "_range", range);
            Set(d, "_knockback", knock);
            Set(d, "_critChance", crit);
            Set(d, "_critMultiplier", 2f);
            Set(d, "_autoAimRange", aimRange);
            Set(d, "_shakeOnAttack", shake);
        }

        private static void SetItem(ItemDefinition item, string id, string displayName, string desc, Sprite icon, int price, Rarity rarity)
        {
            Set(item, "_id", id);
            Set(item, "_displayName", displayName);
            Set(item, "_description", desc);
            Set(item, "_icon", icon);
            Set(item, "_price", price);
            Set(item, "_rarity", (int)rarity);
        }

        // ---- prefabs ------------------------------------------------------------------------

        private static GameObject BuildFx(string name, Sprite sprite, Color color, float lifetime, float endScale, float scale)
        {
            var go = new GameObject(name);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingLayerName = Layers.SortFX;
            var fx = go.AddComponent<PooledFx>();
            Set(fx, "_lifetime", lifetime);
            Set(fx, "_endScale", endScale);
            Set(fx, "_renderer", sr);
            return Save(go, $"{FxDir}/{name}.prefab");
        }

        private static Projectile BuildProjectile(string name, Sprite sprite, float radius, GameObject impactFx, GameObject splashFx)
        {
            var go = new GameObject(name) { layer = Layers.Index(Layers.PlayerProjectile) };
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = Layers.SortFX;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = radius;
            var p = go.AddComponent<Projectile>();
            Set(p, "_impactFx", impactFx);
            Set(p, "_splashFx", splashFx);
            return Save(go, $"{ProjectileDir}/{name}.prefab").GetComponent<Projectile>();
        }

        private static Grenade BuildGrenadePrefab(Sprite sprite, GameObject explosionFx)
        {
            var go = new GameObject("Grenade");
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = Layers.SortFX;
            var g = go.AddComponent<Grenade>();
            Set(g, "_visual", visual.transform);
            Set(g, "_explosionFx", explosionFx);
            return Save(go, $"{ProjectileDir}/Grenade.prefab").GetComponent<Grenade>();
        }

        private static T BuildPickup<T>(string name, Sprite sprite, float radius, System.Action<T> configure) where T : Pickup
        {
            var go = new GameObject(name) { layer = Layers.Index(Layers.Pickup) };
            go.AddComponent<NetworkObject>();
            var nt = go.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            ConfigureTransformSync(nt);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.linearDamping = 4f;
            go.AddComponent<NetworkRigidbody2D>();
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = radius;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = Layers.SortObjects;

            var p = go.AddComponent<T>();
            configure?.Invoke(p);
            return Save(go, $"{PickupDir}/{name}.prefab").GetComponent<T>();
        }

        private static void BuildPlayer(PlayerMovementSettings movement, ItemDatabase db, WeaponDefinition sword,
            WeaponDefinition dagger, WeaponDefinition pistol, PotionDefinition potion, GrenadeDefinition bomb, WeaponPickup weaponPickup)
        {
            var go = new GameObject("Player") { layer = Layers.Index(Layers.Player), tag = "Player" };
            go.AddComponent<NetworkObject>();
            var nt = go.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            ConfigureTransformSync(nt);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            go.AddComponent<NetworkRigidbody2D>();
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.3f;
            col.offset = new Vector2(0f, 0.25f);

            var group = go.AddComponent<SortingGroup>();
            group.sortingLayerName = Layers.SortObjects;
            go.AddComponent<YSortOrder>().dynamic = true;

            var health = go.AddComponent<Health>();
            Set(health, "_team", (int)Team.Player);
            Set(health, "_maxHealth", 100f);
            Set(health, "_invulnerableAfterHit", 0.5f);
            Set(health, "_knockbackScale", 1f);
            go.AddComponent<Wallet>();
            go.AddComponent<StatusEffects>();

            var input = go.AddComponent<PlayerInputReader>();
            Set(input, "_actions", AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath));
            input.enabled = false;

            var avatar = go.AddComponent<PlayerAvatar>();
            Set(avatar, "_inputReader", input);
            var motor = go.AddComponent<PlayerMotor>();
            Set(motor, "_settings", movement);

            var holder = go.AddComponent<WeaponHolder>();
            Set(holder, "_itemDatabase", db);
            SetArray(holder, "_startingWeapons", sword, null);
            SetArray(holder, "_defenderLoadout", dagger);
            Set(holder, "_weaponPickupPrefab", weaponPickup);
            Set(holder, "_maxEnergy", 200);
            Set(holder, "_startEnergy", 200);

            go.AddComponent<AutoAim>();
            go.AddComponent<AttackController>();
            var grenades = go.AddComponent<GrenadeThrower>();
            Set(grenades, "_grenade", bomb);
            Set(grenades, "_startCount", 0);
            Set(grenades, "_attackerBonus", 3);
            var potionSlot = go.AddComponent<PotionSlot>();
            Set(potionSlot, "_startingPotion", potion);
            Set(potionSlot, "_itemDatabase", db);
            go.AddComponent<Interactor>();
            go.AddComponent<GoldGifter>();
            go.AddComponent<PlayerItemReceiver>();

            // Visual child: same scale / renderer setup as the pack's character prefabs.
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            var pack = AssetDatabase.LoadAssetAtPath<GameObject>(AttackerPackPrefab);
            visual.transform.localScale = pack ? pack.transform.localScale : Vector3.one * 2.6f;
            var sr = visual.AddComponent<SpriteRenderer>();
            var packRenderer = pack ? pack.GetComponent<SpriteRenderer>() : null;
            if (packRenderer) { sr.sprite = packRenderer.sprite; sr.spriteSortPoint = packRenderer.spriteSortPoint; }
            var animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AttackerController);
            animator.enabled = false;
            var visuals = visual.AddComponent<PlayerVisuals>();
            Set(visuals, "_renderer", sr);
            Set(visuals, "_animator", animator);
            Set(visuals, "_hunterA", AssetDatabase.LoadAssetAtPath<Texture2D>(HunterA));
            Set(visuals, "_hunterB", AssetDatabase.LoadAssetAtPath<Texture2D>(HunterB));
            Set(visuals, "_attackerSword", AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AttackerController));
            Set(visuals, "_attackerBlaster", AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BlasterController));
            Set(visuals, "_defender", AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(DefenderController));
            // Weapons the pack sheets draw themselves; every other weapon is shown by HeldWeaponVisual.
            SetArray(visuals, "_swordSheetWeapons", sword);
            SetArray(visuals, "_blasterSheetWeapons", pistol);
            SetArray(visuals, "_defenderSheetWeapons", dagger);

            // Held weapon: hand pivot on the root (unscaled) with the icon renderer as its child.
            var hand = new GameObject("HeldWeapon");
            hand.transform.SetParent(go.transform, false);
            var handSprite = new GameObject("Sprite");
            handSprite.transform.SetParent(hand.transform, false);
            var held = hand.AddComponent<HeldWeaponVisual>();
            Set(held, "_sprite", handSprite.AddComponent<SpriteRenderer>());
            Set(held, "_visuals", visuals);

            var anim = go.AddComponent<PlayerAnimator>();
            Set(anim, "_visuals", visuals);
            Set(anim, "_held", held);

            Save(go, PlayerPrefabPath);
        }

        private static void ConfigureTransformSync(NetworkTransform nt)
        {
            nt.SyncPositionZ = false;
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleY = false;
            nt.SyncRotAngleZ = false;
            nt.SyncScaleX = false;
            nt.SyncScaleY = false;
            nt.SyncScaleZ = false;
            nt.Interpolate = true;
        }

        // ---- helpers ------------------------------------------------------------------------

        private static GameObject Save(GameObject go, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>NGO assigns GlobalObjectIdHash in NetworkObject.OnValidate; prefabs saved from code need it run once.</summary>
        private static void StampNetworkObjectHash(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var no = prefab ? prefab.GetComponent<NetworkObject>() : null;
            if (!no) return;
            typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                ?.Invoke(no, null);
            EditorUtility.SetDirty(prefab);
            if (new SerializedObject(no).FindProperty("GlobalObjectIdHash").uintValue == 0) Debug.LogError($"[LD] PlayerBuilder: {path} has no GlobalObjectIdHash");
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"[LD] PlayerBuilder: {target.GetType().Name}.{field} not found"); return; }
            switch (value)
            {
                case null: p.objectReferenceValue = null; break;
                case Object o: p.objectReferenceValue = o; break;
                case float f: p.floatValue = f; break;
                case int i when p.propertyType == SerializedPropertyType.Enum: p.enumValueIndex = i; break;
                case int i: p.intValue = i; break;
                case bool b: p.boolValue = b; break;
                case string str: p.stringValue = str; break;
                case Color c: p.colorValue = c; break;
                case Vector2 v: p.vector2Value = v; break;
                default: Debug.LogError($"[LD] PlayerBuilder: unsupported value for {field}"); break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static void SetArray(Object target, string field, params Object[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
