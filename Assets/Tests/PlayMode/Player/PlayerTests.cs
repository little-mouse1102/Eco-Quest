#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EcoQuest.Tests
{
    public partial class PlayerTests
    {
        private const string PlayerPrefabPath = "Assets/_EcoQuest/Prefabs/Player.prefab";
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private const float Step = 0.02f;

        private Scene testScene;
        private SimulationMode2D previousSimulationMode;
        private bool simulationModeChanged;
        private MonoBehaviour controller;
        private Rigidbody2D body;
        private MethodInfo applyInput;
        private MethodInfo fixedUpdate;
        private PropertyInfo facingRight;
        private PropertyInfo grounded;
        private PhysicsMaterial2D floorMaterial;
        private GameObject fixtureRoot;
        private GameObject fixturePlayer;
        private BoxCollider2D fixtureFloor;
        private Collider2D shape;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            foreach (var existing in Object.FindObjectsOfType<Rigidbody2D>())
            {
                if (existing.simulated && existing.bodyType != RigidbodyType2D.Static)
                {
                    Assert.Inconclusive(
                        "Open an empty scene before running PlayerTests; "
                            + "live body: "
                            + existing.name
                    );
                }
            }

            foreach (var existing in Object.FindObjectsOfType<MonoBehaviour>())
            {
                if (existing.GetType().FullName == "EcoQuest.PlayerController")
                {
                    Assert.Inconclusive(
                        "A live PlayerController is present. Run from an empty scene."
                    );
                }
            }

            Assert.That(Time.fixedDeltaTime, Is.EqualTo(Step).Within(0.0001f));

            testScene = SceneManager.CreateScene("PlayerModuleTest");
            previousSimulationMode = Physics2D.simulationMode;
            simulationModeChanged = true;
            Physics2D.simulationMode = SimulationMode2D.Script;

            var root = new GameObject("TestRoot");
            fixtureRoot = root;
            SceneManager.MoveGameObjectToScene(root, testScene);
            root.transform.position = new Vector3(1000f, 1000f, 0f);
            root.SetActive(false);

            var floor = new GameObject("TestGround");
            floor.transform.SetParent(root.transform, false);
            floor.layer = LayerMask.NameToLayer("Ground");
            floor.transform.localPosition = new Vector3(0f, -0.5f, 0f);

            var floorCollider = floor.AddComponent<BoxCollider2D>();
            fixtureFloor = floorCollider;
            floorCollider.size = new Vector2(30f, 1f);

            floorMaterial = new PhysicsMaterial2D("TestGroundMaterial")
            {
                friction = 0f,
                bounciness = 0f,
            };
            floorCollider.sharedMaterial = floorMaterial;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.That(prefab, Is.Not.Null, "Player prefab was not found.");

            var player = Object.Instantiate(prefab, root.transform);
            fixturePlayer = player;
            player.transform.localPosition = new Vector3(0f, 0.55f, 0f);

            body = player.GetComponent<Rigidbody2D>();
            Assert.That(body, Is.Not.Null, "Player prefab needs a Rigidbody2D.");

            shape = player.GetComponent<Collider2D>();
            Assert.That(shape, Is.Not.Null);
            shape.sharedMaterial = floorMaterial;

            foreach (var behaviour in player.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour.GetType().FullName == "EcoQuest.PlayerController")
                {
                    controller = behaviour;
                }
                behaviour.enabled = false;
            }

            foreach (var animator in player.GetComponentsInChildren<Animator>(true))
            {
                animator.enabled = false;
            }

            Assert.That(controller, Is.Not.Null, "PlayerController was not found on the prefab.");

            var controllerType = controller.GetType();
            applyInput = controllerType.GetMethod("ApplyInput", PrivateInstance);
            fixedUpdate = controllerType.GetMethod("FixedUpdate", PrivateInstance);
            facingRight = controllerType.GetProperty("IsFacingRight");
            grounded = controllerType.GetProperty("IsGrounded");

            Assert.That(applyInput, Is.Not.Null, "ApplyInput method was not found.");
            Assert.That(fixedUpdate, Is.Not.Null, "FixedUpdate method was not found.");
            Assert.That(facingRight, Is.Not.Null);
            Assert.That(grounded, Is.Not.Null);

            root.SetActive(true);
            Physics2D.SyncTransforms();

            for (int i = 0; i < 25; i++)
            {
                SimulateStep(0f);
            }

            Assert.That(
                (bool)grounded.GetValue(controller),
                Is.True,
                $"Test player did not settle on the floor. Position: {body.position}; "
                    + $"velocity: {body.velocity}; floor top: {floorCollider.bounds.max.y}."
            );

            yield return null;
        }

        private void SimulateStep(float horizontal)
        {
            applyInput.Invoke(controller, new object[] { horizontal, 0f, false });
            fixedUpdate.Invoke(controller, null);
            Assert.That(
                Physics2D.Simulate(Step),
                Is.True,
                "Manual physics simulation did not run."
            );
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            try
            {
                if (fixtureRoot != null)
                {
                    fixtureRoot.SetActive(false);
                }

                if (testScene.IsValid() && testScene.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(testScene);
                }
            }
            finally
            {
                if (simulationModeChanged)
                {
                    Physics2D.simulationMode = previousSimulationMode;
                    simulationModeChanged = false;
                }

                if (floorMaterial != null)
                {
                    Object.Destroy(floorMaterial);
                }

                controller = null;
                body = null;
            }
        }
    }
}
#endif
