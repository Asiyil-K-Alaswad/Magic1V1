using System;
using ArcaneArena.CameraRig;
using ArcaneArena.Combat;
using ArcaneArena.Controls;
using ArcaneArena.Dev;
using ArcaneArena.Match;
using ArcaneArena.Player;
using ArcaneArena.Spells;
using ArcaneArena.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ArcaneArena.EditorTools
{
    /// <summary>
    /// Tools > Arcane Arena > Build Prototype Scene. Generates spell assets, materials and a playable
    /// arena scene (player, camera, training dummy, cover, spawn points, match manager). Safe to re-run:
    /// existing assets are reused (so your tuning survives), the scene is regenerated.
    /// </summary>
    public static class ArenaPrototypeBuilder
    {
        const string Root = "Assets/ArcaneArena";
        const string SpellsDir = Root + "/Spells";
        const string MaterialsDir = Root + "/Materials";
        const string ScenesDir = Root + "/Scenes";
        const string ScenePath = ScenesDir + "/Arena.unity";

        [MenuItem("Tools/Arcane Arena/Build Prototype Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(SpellsDir);
            EnsureFolder(MaterialsDir);
            EnsureFolder(ScenesDir);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Load (or create) the spell assets AFTER NewScene: opening a scene in Single mode unloads assets
            // nothing references, which would leave references loaded before it pointing at destroyed objects.
            var spells = CreateSpells();

            BuildArena();
            BuildSpawnPoints();
            new GameObject("Match Manager").AddComponent<MatchManager>();
            var player = BuildPlayer(spells);
            SetupCamera(player);
            BuildDummy(spells.Fireball, player.transform);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;
            Debug.Log($"[Arcane Arena] Built {ScenePath}. Press Play. LMB Arcane Bolt, RMB Ward, E (hold) Fireball, C Mud Wall, " +
                      "Middle mouse Teleport, Space jump, Shift sprint, hold F + W A D then release F for Meteor, Tab score, V swap shoulder, Esc free cursor.");
        }

        // ---------- Spells ----------

        struct SpellSet
        {
            public SpellDefinition Bolt, Ward, Fireball, MudWall, Teleport, Meteor;
        }

        // Numbers mirror the GDD's prototype core (all first-pass guesses). Only applied when an asset is first created.
        static SpellSet CreateSpells()
        {
            var set = new SpellSet();
            set.Bolt = LoadOrCreate<ProjectileSpell>(SpellsDir + "/ArcaneBolt.asset", so =>
            {
                Common(so, "Arcane Bolt", new Color(0.75f, 0.45f, 1f), mana: 0f, cooldown: 0.4f);
                so.FindProperty("repeatWhileHeld").boolValue = true;
                so.FindProperty("speed").floatValue = 45f;
                so.FindProperty("damage").floatValue = 8f;
                so.FindProperty("radius").floatValue = 0.12f;
                so.FindProperty("lifetime").floatValue = 2.5f;
            });
            set.Ward = LoadOrCreate<ShieldSpell>(SpellsDir + "/Ward.asset", so =>
            {
                Common(so, "Ward", new Color(0.3f, 0.7f, 1f), mana: 20f, cooldown: 7f);
                so.FindProperty("absorbAmount").floatValue = 40f;
                so.FindProperty("duration").floatValue = 1.5f;
                so.FindProperty("parryWindow").floatValue = 0.2f;
                so.FindProperty("moveSpeedMultiplier").floatValue = 1f;
            });
            set.Fireball = LoadOrCreate<ChargedProjectileSpell>(SpellsDir + "/Fireball.asset", so =>
            {
                Common(so, "Fireball", new Color(1f, 0.45f, 0.1f), mana: 0f, cooldown: 3f); // mana comes from the tiers
            });
            set.MudWall = LoadOrCreate<MudWallSpell>(SpellsDir + "/MudWall.asset", so =>
            {
                Common(so, "Mud Wall", new Color(0.5f, 0.36f, 0.2f), mana: 30f, cooldown: 15f);
            });
            set.Teleport = LoadOrCreate<TeleportSpell>(SpellsDir + "/Teleport.asset", so =>
            {
                Common(so, "Teleport", new Color(0.55f, 0.95f, 1f), mana: 20f, cooldown: 5f);
                so.FindProperty("charges").intValue = 2;
            });
            set.Meteor = LoadOrCreate<MeteorSpell>(SpellsDir + "/Meteor.asset", so =>
            {
                Common(so, "Meteor", new Color(1f, 0.3f, 0.15f), mana: 35f, cooldown: 14f);
            });
            return set;
        }

        static void Common(SerializedObject so, string displayName, Color color, float mana, float cooldown)
        {
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("color").colorValue = color;
            so.FindProperty("manaCost").floatValue = mana;
            so.FindProperty("cooldown").floatValue = cooldown;
        }

        // ---------- Arena ----------

        static void BuildArena()
        {
            var floorMat = Mat("Floor", new Color(0.32f, 0.33f, 0.36f));
            var wallMat = Mat("Wall", new Color(0.22f, 0.22f, 0.26f));
            var coverMat = Mat("Cover", new Color(0.45f, 0.42f, 0.5f));

            var arena = new GameObject("Arena").transform;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.SetParent(arena);
            floor.transform.localScale = new Vector3(5f, 1f, 5f); // 50 x 50 m
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            const float half = 25f, wallH = 4f;
            Box("Wall N", arena, new Vector3(0, wallH / 2, half), new Vector3(half * 2 + 1, wallH, 1), wallMat);
            Box("Wall S", arena, new Vector3(0, wallH / 2, -half), new Vector3(half * 2 + 1, wallH, 1), wallMat);
            Box("Wall E", arena, new Vector3(half, wallH / 2, 0), new Vector3(1, wallH, half * 2 + 1), wallMat);
            Box("Wall W", arena, new Vector3(-half, wallH / 2, 0), new Vector3(1, wallH, half * 2 + 1), wallMat);

            // Symmetric cover so the 1v1 is fair from either spawn.
            Vector3[] pillars = { new Vector3(-6, 0, 0), new Vector3(6, 0, 0), new Vector3(-12, 0, 8), new Vector3(12, 0, -8), new Vector3(-12, 0, -8), new Vector3(12, 0, 8) };
            foreach (var p in pillars) Box("Pillar", arena, p + Vector3.up * 2f, new Vector3(2, 4, 2), coverMat);
            Box("Low Wall", arena, new Vector3(0, 0.6f, 0), new Vector3(6, 1.2f, 0.6f), coverMat);
            Box("Low Wall", arena, new Vector3(0, 0.6f, 14), new Vector3(5, 1.2f, 0.6f), coverMat);
            Box("Low Wall", arena, new Vector3(0, 0.6f, -14), new Vector3(5, 1.2f, 0.6f), coverMat);
        }

        static readonly Vector3 PlayerStart = new Vector3(0, 0, -19);
        static readonly Vector3 DummyStart = new Vector3(0, 0, 19);

        static void BuildSpawnPoints()
        {
            var root = new GameObject("Spawn Points").transform;
            Vector3[] points =
            {
                PlayerStart, DummyStart,
                new Vector3(-19, 0, 0), new Vector3(19, 0, 0),
                new Vector3(-18, 0, -18), new Vector3(18, 0, 18),
                new Vector3(-18, 0, 18), new Vector3(18, 0, -18),
            };
            foreach (var p in points)
            {
                var go = new GameObject("Spawn Point");
                go.transform.SetParent(root);
                Vector3 toCenter = -p; toCenter.y = 0f;
                go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(toCenter.normalized));
                go.AddComponent<SpawnPoint>();
            }
        }

        // ---------- Player ----------

        static GameObject BuildPlayer(SpellSet spells)
        {
            var player = new GameObject("Player");
            player.transform.SetPositionAndRotation(PlayerStart, Quaternion.identity);

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.4f;

            var body = Visual(PrimitiveType.Capsule, "Body", player.transform, new Vector3(0, 0.9f, 0), new Vector3(0.7f, 0.9f, 0.7f), Mat("Player", new Color(0.25f, 0.5f, 0.9f)));
            Visual(PrimitiveType.Cube, "Visor", body.transform.parent, new Vector3(0, 1.5f, 0.3f), new Vector3(0.45f, 0.12f, 0.15f), Mat("Visor", new Color(0.9f, 0.9f, 1f)));

            var castPoint = new GameObject("CastPoint").transform;
            castPoint.SetParent(player.transform, false);
            castPoint.localPosition = new Vector3(0.4f, 1.35f, 0.5f);

            player.AddComponent<LocalPlayerInput>();
            player.AddComponent<Health>();
            player.AddComponent<Mana>();
            player.AddComponent<PlayerMotor>();
            var caster = player.AddComponent<SpellCaster>();
            player.AddComponent<OfflinePlayerDriver>();
            var participant = player.AddComponent<ArenaParticipant>();
            player.AddComponent<CastingVisuals>();
            player.AddComponent<PlayerHUD>();

            Edit(participant, so => so.FindProperty("displayName").stringValue = "You");
            Edit(caster, so =>
            {
                so.FindProperty("castPoint").objectReferenceValue = castPoint;
                var slots = so.FindProperty("slots");
                slots.arraySize = SpellCaster.MaxSlots;
                // Slot index = InputButton.CastN: 0 LMB, 1 RMB, 2 Q, 3 E, 4 C, 5 MMB, 6 R, 7 X, 8 Z.
                var bySlot = new SpellDefinition[SpellCaster.MaxSlots];
                bySlot[0] = spells.Bolt;
                bySlot[1] = spells.Ward;
                bySlot[3] = spells.Fireball;
                bySlot[4] = spells.MudWall;
                bySlot[5] = spells.Teleport;
                for (int i = 0; i < slots.arraySize; i++)
                    slots.GetArrayElementAtIndex(i).FindPropertyRelative("spell").objectReferenceValue = bySlot[i];

                var sigils = so.FindProperty("sigils");
                sigils.arraySize = 1;
                var meteor = sigils.GetArrayElementAtIndex(0);
                meteor.FindPropertyRelative("sequence").stringValue = "W-A-D";
                meteor.FindPropertyRelative("spell").objectReferenceValue = spells.Meteor;
            });

            int missing = 0;
            for (int i = 0; i < SpellCaster.MaxSlots; i++) if (i == 0 || i == 1 || i == 3 || i == 4 || i == 5) if (!caster.GetSpell(i)) missing++;
            if (!caster.GetSpell(SpellCaster.SigilIndex(0))) missing++;
            if (missing > 0) Debug.LogError($"[Arcane Arena] {missing} spell(s) failed to assign to the player. Check Assets/ArcaneArena/Spells.");
            return player;
        }

        static void SetupCamera(GameObject player)
        {
            var camGO = GameObject.FindWithTag("MainCamera");
            if (!camGO) camGO = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" };
            camGO.transform.SetPositionAndRotation(player.transform.position + new Vector3(0.6f, 2.2f, -3.2f), Quaternion.Euler(10, 0, 0));
            camGO.GetComponent<Camera>().nearClipPlane = 0.05f;
            var tpc = camGO.GetComponent<ThirdPersonCamera>();
            if (!tpc) tpc = camGO.AddComponent<ThirdPersonCamera>();
            Edit(tpc, so => so.FindProperty("target").objectReferenceValue = player.transform);
            Edit(player.GetComponent<LocalPlayerInput>(), so => so.FindProperty("playerCamera").objectReferenceValue = tpc);
        }

        // ---------- Dummy ----------

        static void BuildDummy(SpellDefinition spell, Transform target)
        {
            var dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule); // keeps its CapsuleCollider as the hitbox
            dummy.name = "Training Dummy";
            dummy.transform.SetPositionAndRotation(DummyStart + Vector3.up, Quaternion.Euler(0, 180, 0));
            dummy.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            dummy.GetComponent<Renderer>().sharedMaterial = Mat("Dummy", new Color(0.85f, 0.3f, 0.3f));
            Visual(PrimitiveType.Cube, "Visor", dummy.transform, new Vector3(0, 0.55f, 0.4f), new Vector3(0.55f, 0.12f, 0.2f), Mat("Visor", Color.white));

            dummy.AddComponent<Health>();
            var participant = dummy.AddComponent<ArenaParticipant>();
            Edit(participant, so =>
            {
                so.FindProperty("displayName").stringValue = "Training Dummy";
                so.FindProperty("pivotHeight").floatValue = 1f;
            });
            var caster = dummy.AddComponent<TrainingDummyCaster>();
            Edit(caster, so =>
            {
                so.FindProperty("spell").objectReferenceValue = spell;
                so.FindProperty("target").objectReferenceValue = target;
            });
        }

        // ---------- Helpers ----------

        static GameObject Box(string objName, Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = objName;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Visual(PrimitiveType type, string objName, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = objName;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static Material Mat(string matName, Color color)
        {
            string path = $"{MaterialsDir}/{matName}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Standard");
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static T LoadOrCreate<T>(string path, Action<SerializedObject> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            var other = AssetDatabase.LoadMainAssetAtPath(path);
            if (other)
                Debug.LogWarning($"[Arcane Arena] {path} exists but loads as {other.GetType().Name}, not {typeof(T).Name}. Replacing it.");
            else if (System.IO.File.Exists(path))
                Debug.LogWarning($"[Arcane Arena] {path} exists but Unity can't load it (bad script reference?). Replacing it.");
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            Edit(asset, init);
            return asset;
        }

        static void Edit(Object target, Action<SerializedObject> apply)
        {
            var so = new SerializedObject(target);
            apply(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
