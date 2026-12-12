using System;
using ArcaneArena.CameraRig;
using ArcaneArena.Combat;
using ArcaneArena.Controls;
using ArcaneArena.Dev;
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
    /// arena scene (player, camera, training dummy, cover). Safe to re-run: existing assets are reused,
    /// the scene is regenerated.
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

            var firebolt = LoadOrCreate<ProjectileSpell>(SpellsDir + "/Firebolt.asset", so =>
            {
                so.FindProperty("displayName").stringValue = "Firebolt";
                so.FindProperty("color").colorValue = new Color(1f, 0.45f, 0.1f);
                so.FindProperty("cooldown").floatValue = 0.45f;
                so.FindProperty("repeatWhileHeld").boolValue = true;
            });
            var ward = LoadOrCreate<ShieldSpell>(SpellsDir + "/Ward.asset", so =>
            {
                so.FindProperty("displayName").stringValue = "Ward";
                so.FindProperty("color").colorValue = new Color(0.3f, 0.7f, 1f);
                so.FindProperty("cooldown").floatValue = 8f;
            });

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            BuildArena();
            var player = BuildPlayer(firebolt, ward);
            SetupCamera(player);
            BuildDummy(firebolt, player.transform);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;
            Debug.Log($"[Arcane Arena] Built {ScenePath}. Press Play. LMB Firebolt, RMB Ward, V swap shoulder, Esc free cursor.");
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
            Box("Platform", arena, new Vector3(0, 0.75f, 16), new Vector3(8, 1.5f, 4), coverMat);
            Box("Platform", arena, new Vector3(0, 0.75f, -16), new Vector3(8, 1.5f, 4), coverMat);
        }

        // ---------- Player ----------

        static GameObject BuildPlayer(SpellDefinition primary, SpellDefinition secondary)
        {
            var player = new GameObject("Player");
            player.transform.SetPositionAndRotation(new Vector3(0, 0, -10), Quaternion.identity);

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
            player.AddComponent<PlayerMotor>();
            var caster = player.AddComponent<SpellCaster>();
            player.AddComponent<OfflinePlayerDriver>();
            player.AddComponent<PlayerHUD>();

            Edit(caster, so =>
            {
                so.FindProperty("castPoint").objectReferenceValue = castPoint;
                var slots = so.FindProperty("slots");
                slots.arraySize = SpellCaster.MaxSlots;
                for (int i = 0; i < slots.arraySize; i++)
                    slots.GetArrayElementAtIndex(i).FindPropertyRelative("spell").objectReferenceValue =
                        i == 0 ? primary : i == 1 ? secondary : null;
            });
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
            dummy.transform.SetPositionAndRotation(new Vector3(0, 1f, 10f), Quaternion.Euler(0, 180, 0));
            dummy.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            dummy.GetComponent<Renderer>().sharedMaterial = Mat("Dummy", new Color(0.85f, 0.3f, 0.3f));
            Visual(PrimitiveType.Cube, "Visor", dummy.transform, new Vector3(0, 0.55f, 0.4f), new Vector3(0.55f, 0.12f, 0.2f), Mat("Visor", Color.white));

            dummy.AddComponent<Health>();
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
