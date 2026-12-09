#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace EcoQuest
{
    [InitializeOnLoad]
    public static class PlayerAssetGenerator
    {
        private const string CharacterPath = "Assets/_EcoQuest/Art/Characters/Tayin/";
        private const string AnimationPath = "Assets/_EcoQuest/Art/Characters/Tayin/Animations/";
        private const string ControllerPath = "Assets/_EcoQuest/Art/Characters/Tayin/Tayin.controller";
        private const string PrefabPath = "Assets/_EcoQuest/Prefabs/Player.prefab";

        static PlayerAssetGenerator()
        {
            EditorApplication.delayCall += GenerateIfMissing;
        }

        [MenuItem("EcoQuest/Generate Player Assets")]
        public static void Generate()
        {
            GenerateAssets();
        }

        public static void GenerateAssets()
        {
            EnsureFolder(AnimationPath);
            AssetDatabase.Refresh();

            Sprite idle = LoadSprite("Tayin_Idle.png");
            Sprite walk = LoadSprite("Tayin_Walk.png");
            Sprite jump = LoadSprite("Tayin_Jump.png");
            Sprite fall = LoadSprite("Tayin_Fall.png");
            Sprite climb = LoadSprite("Tayin_Climb.png");
            Sprite collect = LoadSprite("Tayin_Collect.png");

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("OnLadder", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Collect", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState idleState = AddState(stateMachine, "Idle", idle);
            AnimatorState walkState = AddState(stateMachine, "Walk", walk);
            AnimatorState jumpState = AddState(stateMachine, "Jump", jump);
            AnimatorState fallState = AddState(stateMachine, "Fall", fall);
            AnimatorState climbState = AddState(stateMachine, "Climb", climb);
            AnimatorState collectState = AddState(stateMachine, "Collect", collect);
            stateMachine.defaultState = idleState;

            AddTransition(idleState, walkState, false, Condition(AnimatorConditionMode.Greater, 0.1f, "Speed"), Condition(AnimatorConditionMode.If, 0f, "IsGrounded"));
            AddTransition(walkState, idleState, false, Condition(AnimatorConditionMode.Less, 0.1f, "Speed"), Condition(AnimatorConditionMode.If, 0f, "IsGrounded"));

            AddTransition(idleState, jumpState, false, Condition(AnimatorConditionMode.Greater, 0f, "VerticalSpeed"), Condition(AnimatorConditionMode.IfNot, 0f, "IsGrounded"));
            AddTransition(walkState, jumpState, false, Condition(AnimatorConditionMode.Greater, 0f, "VerticalSpeed"), Condition(AnimatorConditionMode.IfNot, 0f, "IsGrounded"));
            AddTransition(idleState, fallState, false, Condition(AnimatorConditionMode.Less, 0f, "VerticalSpeed"), Condition(AnimatorConditionMode.IfNot, 0f, "IsGrounded"));
            AddTransition(walkState, fallState, false, Condition(AnimatorConditionMode.Less, 0f, "VerticalSpeed"), Condition(AnimatorConditionMode.IfNot, 0f, "IsGrounded"));
            AddTransition(jumpState, fallState, false, Condition(AnimatorConditionMode.Less, 0f, "VerticalSpeed"), Condition(AnimatorConditionMode.IfNot, 0f, "IsGrounded"));
            AddTransition(jumpState, idleState, false, Condition(AnimatorConditionMode.If, 0f, "IsGrounded"), Condition(AnimatorConditionMode.Less, 0.1f, "Speed"));
            AddTransition(jumpState, walkState, false, Condition(AnimatorConditionMode.If, 0f, "IsGrounded"), Condition(AnimatorConditionMode.Greater, 0.1f, "Speed"));
            AddTransition(fallState, idleState, false, Condition(AnimatorConditionMode.If, 0f, "IsGrounded"), Condition(AnimatorConditionMode.Less, 0.1f, "Speed"));
            AddTransition(fallState, walkState, false, Condition(AnimatorConditionMode.If, 0f, "IsGrounded"), Condition(AnimatorConditionMode.Greater, 0.1f, "Speed"));

            AddTransition(idleState, climbState, false, Condition(AnimatorConditionMode.If, 0f, "OnLadder"));
            AddTransition(walkState, climbState, false, Condition(AnimatorConditionMode.If, 0f, "OnLadder"));
            AddTransition(jumpState, climbState, false, Condition(AnimatorConditionMode.If, 0f, "OnLadder"));
            AddTransition(fallState, climbState, false, Condition(AnimatorConditionMode.If, 0f, "OnLadder"));
            AddTransition(climbState, jumpState, false, Condition(AnimatorConditionMode.IfNot, 0f, "OnLadder"), Condition(AnimatorConditionMode.Greater, 0f, "VerticalSpeed"));
            AddTransition(climbState, fallState, false, Condition(AnimatorConditionMode.IfNot, 0f, "OnLadder"), Condition(AnimatorConditionMode.Less, 0f, "VerticalSpeed"), Condition(AnimatorConditionMode.IfNot, 0f, "IsGrounded"));
            AddTransition(climbState, idleState, false, Condition(AnimatorConditionMode.IfNot, 0f, "OnLadder"), Condition(AnimatorConditionMode.If, 0f, "IsGrounded"), Condition(AnimatorConditionMode.Less, 0.1f, "Speed"));
            AddTransition(climbState, walkState, false, Condition(AnimatorConditionMode.IfNot, 0f, "OnLadder"), Condition(AnimatorConditionMode.If, 0f, "IsGrounded"), Condition(AnimatorConditionMode.Greater, 0.1f, "Speed"));

            AnimatorStateTransition collectTrigger = stateMachine.AddAnyStateTransition(collectState);
            collectTrigger.hasExitTime = false;
            collectTrigger.duration = 0f;
            collectTrigger.canTransitionToSelf = false;
            collectTrigger.AddCondition(AnimatorConditionMode.If, 0f, "Collect");
            AddTransition(collectState, idleState, true);

            AddSingleSpriteClip("Idle", idle);
            AddSingleSpriteClip("Walk", walk);
            AddSingleSpriteClip("Jump", jump);
            AddSingleSpriteClip("Fall", fall);
            AddSingleSpriteClip("Climb", climb);
            AddSingleSpriteClip("Collect", collect, 0.55f); // 来源：本任务要求拾取动作在画面中清晰可见
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            CreatePlayerPrefab(controller, idle);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("EcoQuest Step 2 generated Tayin.controller and Player.prefab.");
        }

        private static void GenerateIfMissing()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            bool hasController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null;
            bool hasPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            if (hasController && hasPrefab)
            {
                return;
            }

            try
            {
                GenerateAssets();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static Sprite LoadSprite(string fileName)
        {
            string path = CharacterPath + fileName;
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new InvalidOperationException("Could not load Sprite at " + path + ". Check its Texture Type is Sprite (2D and UI).");
            }
            return sprite;
        }

        private static AnimatorState AddState(AnimatorStateMachine machine, string name, Sprite sprite)
        {
            AnimationClip clip = AddSingleSpriteClip(name, sprite);
            AnimatorState state = machine.AddState(name);
            state.motion = clip;
            return state;
        }

        private static AnimationClip AddSingleSpriteClip(string name, Sprite sprite, float singlePoseDuration = 1f / 12f)
        {
            string path = AnimationPath + name + ".anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.frameRate = 12f;
            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            ObjectReferenceKeyframe[] keys =
            {
                new ObjectReferenceKeyframe { time = 0f, value = sprite },
                new ObjectReferenceKeyframe { time = singlePoseDuration, value = sprite }
            };
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = name == "Walk" || name == "Climb";
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorCondition Condition(AnimatorConditionMode mode, float threshold, string parameter)
        {
            return new AnimatorCondition { mode = mode, threshold = threshold, parameter = parameter };
        }

        private static void AddTransition(AnimatorState from, AnimatorState to, bool hasExitTime, params AnimatorCondition[] conditions)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = hasExitTime;
            transition.exitTime = hasExitTime ? 1f : 0f;
            transition.duration = 0f;
            transition.canTransitionToSelf = false;
            foreach (AnimatorCondition condition in conditions)
            {
                transition.AddCondition(condition.mode, condition.threshold, condition.parameter);
            }
        }

        private static void CreatePlayerPrefab(AnimatorController controller, Sprite idleSprite)
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer < 0)
            {
                throw new InvalidOperationException("Create the Player layer in Project Settings > Tags and Layers before generating Player.prefab.");
            }

            GameObject player = new GameObject("Player");
            try
            {
                player.tag = "Player";
                SetLayerRecursively(player.transform, playerLayer);

                Rigidbody2D body = player.AddComponent<Rigidbody2D>();
                body.freezeRotation = true;
                CapsuleCollider2D capsule = player.AddComponent<CapsuleCollider2D>();
                capsule.direction = CapsuleDirection2D.Vertical;

                SpriteRenderer renderer = player.AddComponent<SpriteRenderer>();
                renderer.sprite = idleSprite;
                Animator animator = player.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                PlayerController movement = player.AddComponent<PlayerController>();
                PlayerAnimator animationDriver = player.AddComponent<PlayerAnimator>();
                player.AddComponent<Inventory>();
                player.AddComponent<PlayerInteractor>();
                player.AddComponent<InventoryUI>();

                GameObject groundCheck = new GameObject("GroundCheck");
                groundCheck.transform.SetParent(player.transform, false);
                groundCheck.transform.localPosition = new Vector3(0f, -capsule.size.y * 0.5f, 0f);
                groundCheck.layer = playerLayer;
                SetLayerRecursively(player.transform, playerLayer);

                SerializedObject movementData = new SerializedObject(movement);
                movementData.FindProperty("groundCheck").objectReferenceValue = groundCheck.transform;
                movementData.ApplyModifiedPropertiesWithoutUndo();

                SerializedObject animatorData = new SerializedObject(animationDriver);
                animatorData.FindProperty("animator").objectReferenceValue = animator;
                animatorData.FindProperty("playerController").objectReferenceValue = movement;
                animatorData.FindProperty("rb").objectReferenceValue = body;
                animatorData.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(player, PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(player);
            }
        }

        private static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
            {
                SetLayerRecursively(root.GetChild(i), layer);
            }
        }

        private static void EnsureFolder(string assetFolder)
        {
            string[] parts = assetFolder.TrimEnd('/').Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
#endif
