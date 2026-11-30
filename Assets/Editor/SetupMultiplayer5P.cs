using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using TrainSimulator.Network;
using TrainSimulator.Player;

namespace TrainSimulator.EditorTools
{
    public static class SetupMultiplayer5P
    {
        private const string PlayerPrefabDir = "Assets/_Project/Prefabs/Player";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player_NetworkPrefab.prefab";
        private const string BoxcarPrefabPath = "Assets/_Project/Prefabs/Train/BoxcarWagon_Prefab.prefab";
        private const string StationPrefabPath = "Assets/_Project/Prefabs/World/JapaneseStation_Prefab.prefab";
        private const string NetworkPrefabsListPath = "Assets/_Project/Prefabs/DefaultNetworkPrefabs.asset";
        private const string GameScenePath = "Assets/_Project/Scenes/Stage1_TrainPrototype.unity";
        private const string SharedSystemName = "SharedTrainSystem";
        private const ushort ServerPort = 7777;

        [MenuItem("Tools/Setup 5-Player Co-op")]
        public static void Setup5PlayerCoop()
        {
            EnsureFolder("Assets/_Project/Prefabs");
            EnsureFolder(PlayerPrefabDir);

            // 1. Setup NetworkManager GameObject in active scene (must NOT have NetworkObject on itself)
            GameObject nmGo = GameObject.Find("NetworkManager");
            if (nmGo == null)
            {
                nmGo = new GameObject("NetworkManager");
            }

            RemoveExtraComponents<NetworkObject>(nmGo, keepCount: 0);
            RemoveExtraComponents<NetworkManager>(nmGo, keepCount: 1);

            NetworkManager nm = GetOrAddComponent<NetworkManager>(nmGo);
            UnityTransport transport = GetOrAddComponent<UnityTransport>(nmGo);
            transport.SetConnectionData("127.0.0.1", ServerPort);

            GetOrAddComponent<NetworkLobbyUI>(nmGo);

            // Remove SharedTrainNetworkManager from NetworkManager root if present (NGO forbids NetworkObject on NetworkManager)
            RemoveExtraComponents<SharedTrainNetworkManager>(nmGo, keepCount: 0);

            Transform oldSharedTr = nmGo.transform.Find("SharedTrainNetworkManager");
            if (oldSharedTr != null)
            {
                Object.DestroyImmediate(oldSharedTr.gameObject);
            }

            // Host SharedTrainNetworkManager on its own root object "SharedTrainSystem" with a NetworkObject.
            SharedTrainNetworkManager sharedMgr = EnsureSharedTrainSystemAtSceneRoot();
            GameObject sharedGo = sharedMgr.gameObject;

            if (nm.NetworkConfig == null)
            {
                nm.NetworkConfig = new NetworkConfig();
            }
            nm.NetworkConfig.NetworkTransport = transport;
            nm.NetworkConfig.ConnectionApproval = true;

            // 2. Clean all NetworkPrefabsList assets in Assets/ (remove nulls & duplicates)
            CleanAllNetworkPrefabsLists();
            NetworkPrefabsList prefabsList = EnsureNetworkPrefabsList(nm);

            // 3. Package Scene Player into Player_NetworkPrefab.prefab
            GameObject scenePlayer = FindScenePlayer();
            GameObject playerPrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);

            if (scenePlayer != null)
            {
                GetOrAddComponent<NetworkObject>(scenePlayer);
                GetOrAddComponent<NetworkPlayerController>(scenePlayer);

                PrefabUtility.SaveAsPrefabAsset(scenePlayer, PlayerPrefabPath);
                playerPrefabAsset = EnsurePrefabHasNetworkObject(PlayerPrefabPath, addPlayerController: true);
                scenePlayer.SetActive(false);
                EditorUtility.SetDirty(scenePlayer);
            }
            else if (playerPrefabAsset != null)
            {
                EnsurePrefabHasNetworkObject(PlayerPrefabPath, addPlayerController: true);
                playerPrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            }
            else
            {
                Debug.LogWarning("[SetupMultiplayer5P] No active Player found in scene and no existing Player_NetworkPrefab.prefab.");
            }

            if (playerPrefabAsset != null)
            {
                nm.NetworkConfig.PlayerPrefab = playerPrefabAsset;
                RegisterPrefabInList(prefabsList, playerPrefabAsset);
            }

            // 4. Add NetworkObject to BoxcarWagon_Prefab & JapaneseStation_Prefab (if exists) and register once
            GameObject boxcarPrefab = EnsurePrefabHasNetworkObject(BoxcarPrefabPath, addPlayerController: false);
            if (boxcarPrefab != null)
            {
                RegisterPrefabInList(prefabsList, boxcarPrefab);

                SerializedObject sharedSo = new SerializedObject(sharedMgr);
                SerializedProperty boxcarProp = sharedSo.FindProperty("boxcarWagonPrefab");
                if (boxcarProp != null)
                {
                    boxcarProp.objectReferenceValue = boxcarPrefab;
                    sharedSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            if (File.Exists(StationPrefabPath))
            {
                GameObject stationPrefab = EnsurePrefabHasNetworkObject(StationPrefabPath, addPlayerController: false);
                if (stationPrefab != null)
                {
                    RegisterPrefabInList(prefabsList, stationPrefab);
                }
            }

            // Final deduplication pass on all NetworkPrefabsList assets
            CleanAllNetworkPrefabsLists();

            EditorUtility.SetDirty(prefabsList);
            EditorUtility.SetDirty(nm);
            EditorUtility.SetDirty(sharedMgr);
            EditorUtility.SetDirty(sharedGo);
            EditorUtility.SetDirty(nmGo);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[SetupMultiplayer5P] 5-Player Co-op setup completed, deduplicated, and saved!");
        }

        /// <summary>
        /// Opens the game scene, repairs the shared co-op object and saves. Usable from the command line:
        /// Unity -batchmode -projectPath . -executeMethod TrainSimulator.EditorTools.SetupMultiplayer5P.RepairSharedTrainSystemInGameScene -quit
        /// </summary>
        public static void RepairSharedTrainSystemInGameScene()
        {
            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            RepairSharedTrainSystem();
        }

        [MenuItem("Tools/Repair Co-op Shared Train System")]
        public static void RepairSharedTrainSystem()
        {
            SharedTrainNetworkManager sharedMgr = EnsureSharedTrainSystemAtSceneRoot();
            EditorUtility.SetDirty(sharedMgr.gameObject);
            EditorSceneManager.MarkSceneDirty(sharedMgr.gameObject.scene);
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[SetupMultiplayer5P] SharedTrainSystem is a scene root object with a NetworkObject.");
        }

        /// <summary>
        /// The shared co-op object must NOT live on or under the NetworkManager: Netcode strips the
        /// NetworkObject from anything in the NetworkManager's hierarchy, and a NetworkBehaviour without a
        /// NetworkObject is never spawned. It therefore gets its own root GameObject in the scene.
        /// </summary>
        private static SharedTrainNetworkManager EnsureSharedTrainSystemAtSceneRoot()
        {
            SharedTrainNetworkManager sharedMgr = null;
            SharedTrainNetworkManager[] existing = Object.FindObjectsByType<SharedTrainNetworkManager>(FindObjectsInactive.Include);
            for (int i = 0; i < existing.Length; i++)
            {
                // One that sits on the NetworkManager itself cannot be kept.
                if (existing[i].GetComponent<NetworkManager>() != null)
                {
                    Object.DestroyImmediate(existing[i], true);
                    continue;
                }

                if (sharedMgr == null)
                {
                    sharedMgr = existing[i];
                }
                else
                {
                    Debug.LogWarning($"[SetupMultiplayer5P] Removing duplicate SharedTrainNetworkManager on '{existing[i].name}'.");
                    Object.DestroyImmediate(existing[i].gameObject);
                }
            }

            GameObject sharedGo = sharedMgr != null ? sharedMgr.gameObject : new GameObject(SharedSystemName);

            // Move it out of the NetworkManager hierarchy BEFORE adding the NetworkObject.
            if (sharedGo.transform.parent != null)
            {
                sharedGo.transform.SetParent(null, true);
            }
            sharedGo.name = SharedSystemName;
            if (!sharedGo.activeSelf) sharedGo.SetActive(true);

            GetOrAddComponent<NetworkObject>(sharedGo);
            if (sharedMgr == null) sharedMgr = sharedGo.AddComponent<SharedTrainNetworkManager>();
            return sharedMgr;
        }

        private static void CleanAllNetworkPrefabsLists()
        {
            string[] guids = AssetDatabase.FindAssets("t:NetworkPrefabsList", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                NetworkPrefabsList list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(path);
                if (list == null) continue;

                SerializedObject so = new SerializedObject(list);
                SerializedProperty listProp = so.FindProperty("List");
                if (listProp != null && listProp.isArray)
                {
                    HashSet<GameObject> seen = new HashSet<GameObject>();
                    bool changed = false;

                    for (int idx = listProp.arraySize - 1; idx >= 0; idx--)
                    {
                        SerializedProperty element = listProp.GetArrayElementAtIndex(idx);
                        SerializedProperty prefabProp = element != null ? element.FindPropertyRelative("Prefab") : null;
                        GameObject prefabObj = prefabProp != null ? prefabProp.objectReferenceValue as GameObject : null;

                        if (prefabObj == null || !seen.Add(prefabObj))
                        {
                            listProp.DeleteArrayElementAtIndex(idx);
                            changed = true;
                        }
                    }

                    if (changed)
                    {
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(list);
                    }
                }
            }
        }

        private static GameObject FindScenePlayer()
        {
            GameObject byName = GameObject.Find("Player");
            if (byName != null) return byName;

            FirstPersonController fpc = Object.FindAnyObjectByType<FirstPersonController>(FindObjectsInactive.Include);
            return fpc != null ? fpc.gameObject : null;
        }

        private static GameObject EnsurePrefabHasNetworkObject(string prefabPath, bool addPlayerController)
        {
            if (!File.Exists(prefabPath))
            {
                return null;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null) return null;

            bool modified = false;
            if (contents.GetComponent<NetworkObject>() == null)
            {
                contents.AddComponent<NetworkObject>();
                modified = true;
            }

            if (addPlayerController)
            {
                if (!contents.activeSelf)
                {
                    contents.SetActive(true);
                    modified = true;
                }

                if (contents.GetComponent<NetworkPlayerController>() == null)
                {
                    contents.AddComponent<NetworkPlayerController>();
                    modified = true;
                }

                Camera[] cams = contents.GetComponentsInChildren<Camera>(true);
                for (int i = 0; i < cams.Length; i++)
                {
                    if (!cams[i].enabled) { cams[i].enabled = true; modified = true; }
                    if (!cams[i].gameObject.activeSelf) { cams[i].gameObject.SetActive(true); modified = true; }
                    if (!cams[i].gameObject.CompareTag("MainCamera")) { cams[i].gameObject.tag = "MainCamera"; modified = true; }
                }

                AudioListener[] listeners = contents.GetComponentsInChildren<AudioListener>(true);
                for (int i = 0; i < listeners.Length; i++)
                {
                    if (!listeners[i].enabled) { listeners[i].enabled = true; modified = true; }
                }
            }

            if (modified)
            {
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }

            PrefabUtility.UnloadPrefabContents(contents);
            return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        }

        private static NetworkPrefabsList EnsureNetworkPrefabsList(NetworkManager nm)
        {
            NetworkPrefabsList list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsListPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, NetworkPrefabsListPath);
            }

            if (nm.NetworkConfig.Prefabs != null)
            {
                // Keep ONLY our canonical DefaultNetworkPrefabs.asset linked on NetworkManager
                // so duplicate lists (e.g. Assets/DefaultNetworkPrefabs.asset) do not double-register prefabs.
                nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
                nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
            }

            return list;
        }

        private static void RegisterPrefabInList(NetworkPrefabsList list, GameObject prefab)
        {
            if (list == null || prefab == null) return;

            foreach (NetworkPrefab entry in list.PrefabList)
            {
                if (entry != null && entry.Prefab == prefab) return;
            }

            list.Add(new NetworkPrefab { Prefab = prefab });
        }

        private static void RemoveExtraComponents<T>(GameObject go, int keepCount) where T : Component
        {
            T[] comps = go.GetComponents<T>();
            for (int i = comps.Length - 1; i >= keepCount; i--)
            {
                Object.DestroyImmediate(comps[i], true);
            }
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null) comp = go.AddComponent<T>();
            return comp;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace("\\", "/");
            string folderName = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(folderName))
            {
                if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }
    }
}
