#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoQuest
{
    public static class TestLandingRunwayBuilder
    {
        private const string ScenePath = "Assets/_EcoQuest/Scenes/Test_Level.unity";
        private const string PlayerPrefabPath = "Assets/_EcoQuest/Prefabs/Player.prefab";
        private const string TestGroundSpritePath = "Assets/_EcoQuest/Art/Environment/TestGround.png";
        [MenuItem("EcoQuest/Build Landing Test Runway")]
        public static void BuildAndSave()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                throw new InvalidOperationException("Open the project scene before building the test runway.");
            }

            int groundLayer = RequireLayer("Ground");
            int ladderLayer = RequireLayer("Ladder");
            int playerLayer = RequireLayer("Player");

            Sprite testSprite = LoadOrCreateTestSquare();
            GameObject ground = FindInScene(scene, "Ground");
            if (ground == null)
            {
                ground = new GameObject("Ground");
                SceneManager.MoveGameObjectToScene(ground, scene);
            }
            ground.layer = groundLayer;
            ground.transform.SetParent(null);
            ground.transform.position = new Vector3(0f, -2f, 0f); // Test runway placement, per user steps 2-4.
            ground.transform.rotation = Quaternion.identity;
            ground.transform.localScale = new Vector3(14f, 0.5f, 1f); // Long flat test platform, per user step 2.

            SpriteRenderer groundRenderer = ground.GetComponent<SpriteRenderer>();
            if (groundRenderer == null) groundRenderer = ground.AddComponent<SpriteRenderer>();
            groundRenderer.sprite = testSprite;
            groundRenderer.color = new Color(0.35f, 0.65f, 0.35f, 1f);

            BoxCollider2D groundCollider = ground.GetComponent<BoxCollider2D>();
            if (groundCollider == null) groundCollider = ground.AddComponent<BoxCollider2D>();
            groundCollider.isTrigger = false;
            groundCollider.offset = Vector2.zero;
            groundCollider.size = Vector2.one;

            GameObject ladder = FindInScene(scene, "Ladder");
            if (ladder == null)
            {
                ladder = new GameObject("Ladder");
                SceneManager.MoveGameObjectToScene(ladder, scene);
            }
            ladder.layer = ladderLayer;
            ladder.transform.SetParent(null);
            ladder.transform.position = new Vector3(3f, -0.75f, 0f); // Offset the climb trigger from the landing test line.
            ladder.transform.rotation = Quaternion.identity;
            ladder.transform.localScale = Vector3.one;

            BoxCollider2D ladderCollider = ladder.GetComponent<BoxCollider2D>();
            if (ladderCollider == null) ladderCollider = ladder.AddComponent<BoxCollider2D>();
            ladderCollider.offset = Vector2.zero;
            ladderCollider.size = new Vector2(0.8f, 4f);
            ladderCollider.isTrigger = true;

            PlayerController controller = FindComponentInScene<PlayerController>(scene);
            GameObject player;
            if (controller == null)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                if (prefab == null) throw new InvalidOperationException("Player.prefab was not found.");
                player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                controller = player.GetComponent<PlayerController>();
            }
            else
            {
                player = controller.gameObject;
            }

            if (controller == null) throw new InvalidOperationException("Player.prefab has no PlayerController.");
            player.name = "Player";
            player.tag = "Player";
            SetLayerRecursively(player.transform, playerLayer);
            player.transform.position = new Vector3(0f, 1f, 0f); // Spawn above the floor, per user step 4.

            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            CapsuleCollider2D capsule = player.GetComponent<CapsuleCollider2D>();
            if (body == null || capsule == null) throw new InvalidOperationException("Player requires Rigidbody2D and CapsuleCollider2D.");
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 3f;
            body.freezeRotation = true;
            capsule.enabled = true;
            capsule.isTrigger = false;

            Camera camera = FindComponentInScene<Camera>(scene);
            if (camera == null)
            {
                GameObject cameraObject = new GameObject("Main Camera");
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                camera = cameraObject.AddComponent<Camera>();
                cameraObject.tag = "MainCamera";
            }
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.transform.rotation = Quaternion.identity;

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException("Unity did not save Test_Level.unity.");
            }

            Debug.Log($"Landing runway saved. Ground layer={groundLayer}, Player layer={playerLayer}, Ladder layer={ladderLayer}; ground trigger={groundCollider.isTrigger}; ladder trigger={ladderCollider.isTrigger}; collision ignored={Physics2D.GetIgnoreLayerCollision(playerLayer, groundLayer)}.", player);
        }

        private static Sprite LoadOrCreateTestSquare()
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TestGroundSpritePath);
            if (sprite != null) return sprite;

            byte[] png = CreateWhitePng();
            System.IO.File.WriteAllBytes(TestGroundSpritePath, png);
            AssetDatabase.ImportAsset(TestGroundSpritePath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(TestGroundSpritePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TestGroundSpritePath);
            if (sprite == null) throw new InvalidOperationException("TestGround sprite import failed.");
            return sprite;
        }

        private static byte[] CreateWhitePng()
        {
            Texture2D texture = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            texture.SetPixels(pixels);
            texture.Apply();
            byte[] result = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            return result;
        }

        private static int RequireLayer(string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0) throw new InvalidOperationException("Missing project layer: " + layerName);
            return layer;
        }

        private static GameObject FindInScene(Scene scene, string objectName)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
                foreach (Transform item in transforms)
                {
                    if (item.name == objectName) return item.gameObject;
                }
            }
            return null;
        }

        private static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component != null) return component;
            }
            return null;
        }

        private static void SetLayerRecursively(Transform target, int layer)
        {
            target.gameObject.layer = layer;
            for (int i = 0; i < target.childCount; i++)
            {
                SetLayerRecursively(target.GetChild(i), layer);
            }
        }
    }
}
#endif
