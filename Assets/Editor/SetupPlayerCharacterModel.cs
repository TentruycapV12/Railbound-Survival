using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using TrainSimulator.Network;
using TrainSimulator.Player;

namespace TrainSimulator.EditorTools
{
    /// <summary>
    /// Turns Charfemale.fbx into the body other players see in co-op:
    /// generic rig, looping in-place Idle/Walk/Run clips, an Animator driven by a "Speed" float,
    /// a URP Lit material, a prefab scaled to player height, and the reference on the player prefab.
    /// Safe to run again after replacing the FBX.
    /// </summary>
    public static class SetupPlayerCharacterModel
    {
        private const string ModelPath = "Assets/_Project/Models/Characters/Charfemale.fbx";
        private const string ControllerPath = "Assets/_Project/Animations/AC_Survivor.controller";
        private const string MaterialPath = "Assets/_Project/Materials/Mat_SurvivorFemale.mat";
        private const string AvatarPrefabPath = "Assets/_Project/Prefabs/Player/PF_PlayerAvatar_Female.prefab";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player_NetworkPrefab.prefab";

        // The player's CharacterController is 1.8 m tall.
        private const float TargetHeight = 1.75f;

        // Blend thresholds in metres per second (the player walks at 5 and sprints at 8.2).
        private const float WalkSpeed = 3.0f;
        private const float RunSpeed = 6.5f;

        [MenuItem("Tools/Setup Player Character Model")]
        public static void Setup()
        {
            if (!File.Exists(ModelPath))
            {
                Debug.LogError($"[SetupPlayerCharacterModel] Model not found at {ModelPath}.");
                return;
            }

            ConfigureImporter();

            AnimationClip idle, walk, run;
            FindClips(out idle, out walk, out run);
            if (idle == null && walk == null && run == null)
            {
                Debug.LogWarning("[SetupPlayerCharacterModel] The model has no animation clips; the body will not animate.");
            }

            AnimatorController controller = BuildController(idle, walk, run);
            Material material = BuildMaterial();
            GameObject avatarPrefab = BuildAvatarPrefab(controller, material);
            AssignToPlayerPrefab(avatarPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SetupPlayerCharacterModel] Character model is set up as the remote player body.");
        }

        private static void ConfigureImporter()
        {
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = true;

            // The mesh has about a million triangles. Let Unity build lighter levels of detail so
            // distant players are drawn with far fewer.
            importer.generateMeshLods = true;

            // Generic, not Humanoid: the model's rest pose is a walking stride rather than a T-pose,
            // so Unity's humanoid retargeting distorts its clips. The clips are only ever played on
            // this model, so they are played directly on its own bones.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();

            // Use the hips as the root-motion node. The Animator runs with root motion off, so the
            // forward travel in Walk/Run is dropped and the body animates in place; the game moves it.
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            string hipsPath = model != null ? FindChildPath(model.transform, "Hips") : null;
            if (!string.IsNullOrEmpty(hipsPath))
            {
                importer.motionNodeName = hipsPath;
            }
            else
            {
                Debug.LogWarning("[SetupPlayerCharacterModel] No 'Hips' bone found; clips may travel instead of playing in place.");
            }

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                int separator = clips[i].name.LastIndexOf('|');
                if (separator >= 0) clips[i].name = clips[i].name.Substring(separator + 1);
                clips[i].loopTime = true;
                // Turning and bobbing stay in the pose; only the horizontal travel is treated as root motion.
                clips[i].lockRootRotation = true;
                clips[i].lockRootHeightY = true;
                clips[i].lockRootPositionXZ = false;
                clips[i].keepOriginalOrientation = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        private static Transform FindChild(Transform root, string childName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t != root && t.name == childName) return t;
            }
            return null;
        }

        private static string FindChildPath(Transform root, string childName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root || t.name != childName) continue;
                string path = t.name;
                for (Transform p = t.parent; p != null && p != root; p = p.parent) path = p.name + "/" + path;
                return path;
            }
            return null;
        }

        private static void FindClips(out AnimationClip idle, out AnimationClip walk, out AnimationClip run)
        {
            idle = null; walk = null; run = null;
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
            {
                AnimationClip clip = asset as AnimationClip;
                if (clip == null || clip.name.StartsWith("__preview__")) continue;

                string lower = clip.name.ToLowerInvariant();
                if (lower.Contains("idle")) idle = clip;
                else if (lower.Contains("walk")) walk = clip;
                else if (lower.Contains("run")) run = clip;
            }
        }

        private static AnimatorController BuildController(AnimationClip idle, AnimationClip walk, AnimationClip run)
        {
            EnsureFolder(Path.GetDirectoryName(ControllerPath).Replace("\\", "/"));
            AssetDatabase.DeleteAsset(ControllerPath);

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

            BlendTree tree;
            controller.CreateBlendTreeInController("Locomotion", out tree);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;

            // Missing clips fall back to the nearest one so the tree is always playable.
            AnimationClip idleClip = idle ?? walk ?? run;
            AnimationClip walkClip = walk ?? run ?? idle;
            AnimationClip runClip = run ?? walk ?? idle;
            if (idleClip != null) tree.AddChild(idleClip, 0f);
            if (walkClip != null) tree.AddChild(walkClip, WalkSpeed);
            if (runClip != null) tree.AddChild(runClip, RunSpeed);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static Material BuildMaterial()
        {
            EnsureFolder(Path.GetDirectoryName(MaterialPath).Replace("\\", "/"));

            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, MaterialPath);

                // The FBX carries no texture, only a flat colour: start from that colour.
                Color baseColor = new Color(0.72f, 0.66f, 0.60f);
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                Renderer source = model != null ? model.GetComponentInChildren<Renderer>() : null;
                if (source != null && source.sharedMaterial != null && source.sharedMaterial.HasProperty("_Color"))
                {
                    baseColor = source.sharedMaterial.GetColor("_Color");
                }
                material.SetColor("_BaseColor", baseColor);
                material.SetFloat("_Smoothness", 0.2f);
                EditorUtility.SetDirty(material);
            }
            return material;
        }

        private static GameObject BuildAvatarPrefab(AnimatorController controller, Material material)
        {
            EnsureFolder(Path.GetDirectoryName(AvatarPrefabPath).Replace("\\", "/"));

            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            GameObject root = new GameObject(Path.GetFileNameWithoutExtension(AvatarPrefabPath));
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);

            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                Material[] shared = renderer.sharedMaterials;
                for (int i = 0; i < shared.Length; i++) shared[i] = material;
                renderer.sharedMaterials = shared;

                SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
                if (skinned != null) skinned.updateWhenOffscreen = true;
            }

            // Scale to player height and stand the feet on the ground.
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

                if (bounds.size.y > 0.0001f)
                {
                    float scale = TargetHeight / bounds.size.y;
                    model.transform.localScale = model.transform.localScale * scale;
                    model.transform.localPosition = new Vector3(
                        -bounds.center.x * scale, -bounds.min.y * scale, -bounds.center.z * scale);
                }
            }

            // Feet: the clips sit at different heights, so a small component keeps the lower foot on
            // the ground. The ankle height is read from the rest pose, where the lower boot is planted.
            Transform leftFoot = FindChild(model.transform, "LeftFoot");
            Transform rightFoot = FindChild(model.transform, "RightFoot");
            if (leftFoot != null && rightFoot != null)
            {
                float ankle = Mathf.Clamp(Mathf.Min(leftFoot.position.y, rightFoot.position.y) - root.transform.position.y, 0.02f, 0.25f);
                AvatarFootGrounder grounder = root.AddComponent<AvatarFootGrounder>();
                grounder.Configure(model.transform, leftFoot, rightFoot, ankle);
            }
            else
            {
                Debug.LogWarning("[SetupPlayerCharacterModel] Foot bones not found; feet will not be kept on the ground.");
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, AvatarPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void AssignToPlayerPrefab(GameObject avatarPrefab)
        {
            if (avatarPrefab == null || !File.Exists(PlayerPrefabPath))
            {
                Debug.LogWarning($"[SetupPlayerCharacterModel] {PlayerPrefabPath} not found; avatar prefab was not assigned.");
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            NetworkPlayerController player = contents.GetComponent<NetworkPlayerController>();
            if (player != null)
            {
                SerializedObject serialized = new SerializedObject(player);
                SerializedProperty property = serialized.FindProperty("remoteAvatarPrefab");
                if (property != null)
                {
                    property.objectReferenceValue = avatarPrefab;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
                }
            }
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static void EnsureFolder(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath) || AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath).Replace("\\", "/");
            string name = Path.GetFileName(folderPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
