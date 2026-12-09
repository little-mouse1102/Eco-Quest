#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoQuest
{
    public static class Step34AssetGenerator
    {
        private const string PrefabFolder = "Assets/_EcoQuest/Prefabs";
        private const string AshiAnimationFolder = "Assets/_EcoQuest/Art/Characters/Ashi/Animations";
        private const string PlayerPrefabPath = "Assets/_EcoQuest/Prefabs/Player.prefab";

        private static readonly string[] DataPaths =
        {
            "Assets/_EcoQuest/Data/Trash_Newspaper.asset",
            "Assets/_EcoQuest/Data/Trash_FishSkeleton.asset",
            "Assets/_EcoQuest/Data/Trash_WaterBottle.asset",
            "Assets/_EcoQuest/Data/Trash_SodaCan.asset"
        };

        private static readonly string[] PrefabNames =
        {
            "TrashItem_Newspaper",
            "TrashItem_FishSkeleton",
            "TrashItem_WaterBottle",
            "TrashItem_SodaCan"
        };

        // 来源：用户指定的 Test_Level 垃圾摆放坐标（Step 3 & 4 验收场景）。
        private static readonly float[] TestTrashXPositions = { -5f, -2f, 2f, 5f };
        private const float TestTrashYPosition = -1f;

        [MenuItem("EcoQuest/Generate Step 3 & 4 Assets")]
        public static void Generate()
        {
            PlayerAssetGenerator.GenerateAssets();
            GenerateTrashPrefabs();
            GenerateAshiFallClip();
            AddPlayerSystemsToPrefab();
            if (SceneManager.GetActiveScene().name == "Test_Level") PlaceTestTrash();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("EcoQuest Step 3 & 4 assets generated.");
        }

        [MenuItem("EcoQuest/Place Step 3 Test Trash in Active Scene")]
        public static void PlaceTestTrash()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject player = null;
            GameObject ground = GameObject.Find("Ground");
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                PlayerController controller = root.GetComponentInChildren<PlayerController>(true);
                if (controller != null) { player = controller.gameObject; break; }
            }
            Collider2D groundCollider = ground != null ? ground.GetComponent<Collider2D>() : null;
            if (player == null || groundCollider == null)
            {
                throw new InvalidOperationException("The active scene needs a Player prefab instance and a Ground collider.");
            }

            int placedCount = 0;
            for (int i = 0; i < PrefabNames.Length; i++)
            {
                GameObject trash = GameObject.Find(PrefabNames[i]);
                if (trash == null)
                {
                    GameObject trashPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/" + PrefabNames[i] + ".prefab");
                    if (trashPrefab == null) throw new InvalidOperationException("Missing trash prefab: " + PrefabNames[i]);
                    trash = PrefabUtility.InstantiatePrefab(trashPrefab, scene) as GameObject;
                    if (trash == null) throw new InvalidOperationException("Could not place trash prefab: " + PrefabNames[i]);
                }
                trash.transform.position = new Vector3(TestTrashXPositions[i], TestTrashYPosition, 0f);
                placedCount++;
            }

            if (placedCount > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log("Placed " + placedCount + " Step 3 test trash prefabs in " + scene.name + ".");
        }

        private static void GenerateTrashPrefabs()
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            if (interactableLayer < 0)
            {
                throw new InvalidOperationException("Create the Interactable layer in Project Settings > Tags and Layers.");
            }

            for (int i = 0; i < DataPaths.Length; i++)
            {
                TrashData data = AssetDatabase.LoadAssetAtPath<TrashData>(DataPaths[i]);
                if (data == null)
                {
                    throw new InvalidOperationException("Missing TrashData asset: " + DataPaths[i]);
                }
                if (data.Icon == null)
                {
                    throw new InvalidOperationException("TrashData has no icon: " + DataPaths[i]);
                }

                GameObject item = new GameObject(PrefabNames[i]);
                try
                {
                    item.tag = "TrashItem";
                    item.layer = interactableLayer;
                    item.transform.localScale = Vector3.one * 0.35f; // 来源：Step 3 & 4 场景拾取物默认展示比例

                    SpriteRenderer renderer = item.AddComponent<SpriteRenderer>();
                    renderer.sprite = data.Icon;
                    renderer.sortingOrder = 1;

                    BoxCollider2D collider = item.AddComponent<BoxCollider2D>();
                    collider.size = data.Icon.bounds.size;
                    collider.isTrigger = true;

                    TrashItem trashItem = item.AddComponent<TrashItem>();
                    SerializedObject serializedItem = new SerializedObject(trashItem);
                    serializedItem.FindProperty("trashData").objectReferenceValue = data;
                    serializedItem.ApplyModifiedPropertiesWithoutUndo();

                    PrefabUtility.SaveAsPrefabAsset(item, PrefabFolder + "/" + PrefabNames[i] + ".prefab");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(item);
                }
            }
        }

        private static void GenerateAshiFallClip()
        {
            EnsureFolder(AshiAnimationFolder);
            const string spritePath = "Assets/_EcoQuest/Art/Characters/Ashi/Ashi_Fall.png";
            Sprite fallSprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            if (fallSprite == null)
            {
                throw new InvalidOperationException("Ashi_Fall.png must be imported as a Sprite before generating its clip.");
            }

            const string clipPath = AshiAnimationFolder + "/Fall.anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.frameRate = 12f;
            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            ObjectReferenceKeyframe[] keys =
            {
                new ObjectReferenceKeyframe { time = 0f, value = fallSprite },
                new ObjectReferenceKeyframe { time = 1f / 12f, value = fallSprite }
            };
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
            EditorUtility.SetDirty(clip);
        }

        private static void AddPlayerSystemsToPrefab()
        {
            RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                "Assets/_EcoQuest/Art/Characters/Tayin/Tayin.controller");
            if (controller == null)
            {
                throw new InvalidOperationException("Tayin.controller could not be loaded from the project asset database.");
            }

            GameObject player = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Animator animator = player.GetComponent<Animator>();
                if (animator == null) animator = player.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.enabled = true;

                if (player.GetComponent<Inventory>() == null) player.AddComponent<Inventory>();
                if (player.GetComponent<PlayerInteractor>() == null) player.AddComponent<PlayerInteractor>();
                if (player.GetComponent<InventoryUI>() == null) player.AddComponent<InventoryUI>();
                PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(player);
            }

            // Keep already-open test scenes in sync with the repaired Player prefab.
            for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
            {
                Scene scene = SceneManager.GetSceneAt(sceneIndex);
                if (!scene.isLoaded) continue;
                bool changed = false;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Animator sceneAnimator in root.GetComponentsInChildren<Animator>(true))
                    {
                        if (sceneAnimator.gameObject.name != "Player" || sceneAnimator.runtimeAnimatorController == controller) continue;
                        sceneAnimator.runtimeAnimatorController = controller;
                        EditorUtility.SetDirty(sceneAnimator);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(sceneAnimator);
                        changed = true;
                    }
                }
                if (changed)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
            }
        }

        private static void EnsureFolder(string assetFolder)
        {
            string[] parts = assetFolder.TrimEnd('/').Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
#endif
