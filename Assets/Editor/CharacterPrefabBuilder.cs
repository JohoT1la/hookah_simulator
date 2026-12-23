using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

namespace HookahSimulator.EditorTools
{
    /// <summary>
    /// Собирает Assets/Prefab/Character_Bartender.prefab: FBX персонажа,
    /// Humanoid-аватар и контроллер Idle/Walking из Character_Bartender_Anims.fbx.
    /// </summary>
    public static class CharacterPrefabBuilder
    {
        private const string FbxPath = "Assets/Model/Character_Bartender.fbx";
        private const string AnimsFbxPath = "Assets/Model/Character_Bartender_Anims.fbx";
        private const string PrefabPath = "Assets/Prefab/Character_Bartender.prefab";
        private const string ControllerPath = "Assets/Settings/Character_Bartender.controller";

        [MenuItem("Hookah/Персонаж/Собрать префаб бармена")]
        public static void Build()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var animsFbx = AssetDatabase.LoadAssetAtPath<GameObject>(AnimsFbxPath);
            if (fbx == null || animsFbx == null)
            {
                Debug.LogError($"Не найдены FBX ({fbx == null}, {animsFbx == null})");
                return;
            }

            var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(FbxPath);
            var idle = LoadClip("Idle");
            var walk = LoadClip("Walking");
            if (avatar == null || idle == null || walk == null)
            {
                Debug.LogError($"Не найдены аватар ({avatar == null}) или клипы ({idle == null}, {walk == null})");
                return;
            }

            var controller = BuildController(avatar, idle, walk);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            instance.name = "Character_Bartender";
            var animator = instance.GetComponent<Animator>();
            if (animator == null)
                animator = instance.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);
            AssetDatabase.SaveAssets();
            Debug.Log($"Готово: {PrefabPath}, контроллер {ControllerPath}");
        }

        private static AnimationClip LoadClip(string takeName)
        {
            var subs = AssetDatabase.LoadAllAssetsAtPath(AnimsFbxPath);
            foreach (var a in subs)
                if (a is AnimationClip clip && clip.name.Contains(takeName))
                    return clip;
            return null;
        }

        private static RuntimeAnimatorController BuildController(Avatar avatar, AnimationClip idle, AnimationClip walk)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (existing != null)
                return existing;

            var ac = new AnimatorController { name = "Character_Bartender" };
            ac.AddLayer("Base");
            var root = ac.layers[0].stateMachine;
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);

            var idleState = root.AddState("Idle");
            idleState.motion = idle;
            root.defaultState = idleState;

            var walkState = root.AddState("Walking");
            walkState.motion = walk;
            walkState.speedParameter = "Speed";

            var toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0.15f;
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            var toIdle = walkState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.15f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            AssetDatabase.CreateAsset(ac, ControllerPath);
            AssetDatabase.SaveAssets();
            return ac;
        }
    }
}
