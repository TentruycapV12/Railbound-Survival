using System;
using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.AI;
using TrainSimulator.Core;
using TrainSimulator.Train;

namespace TrainSimulator.World
{
    [Serializable]
    public class RouteStopData
    {
        public int index;
        public StopType stopType;
        public float zPosition;
        public bool spawned;
        public bool cleared;
    }

    public class TrackGenerator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameBalanceConfig config;
        [SerializeField] private TrainController trainController;
        [SerializeField] private BloodMoonSpawner spawner;
        [SerializeField] private StationArrivalController stationArrival;

        [Header("Materials")]
        [SerializeField] private Material matGround;
        [SerializeField] private Material matRail;
        [SerializeField] private Material matBallast;
        [SerializeField] private Material matTie;
        [SerializeField] private Material matCoal;
        [SerializeField] private Material matIron;
        [SerializeField] private Material matCrystal;
        [SerializeField] private Material matRock;

        [Header("Prefab Pools")]
        [SerializeField] private List<GameObject> treePrefabs = new List<GameObject>();
        [SerializeField] private List<GameObject> rockPrefabs = new List<GameObject>();
        [SerializeField] private List<GameObject> fallenLogPrefabs = new List<GameObject>();
        [SerializeField] private List<GameObject> branchPrefabs = new List<GameObject>();
        [SerializeField] private List<GameObject> fernPrefabs = new List<GameObject>();
        [SerializeField] private GameObject cratePrefab;
        [SerializeField] private GameObject tentPrefab;
        [SerializeField] private GameObject campfirePrefab;
        [SerializeField] private GameObject oilBarrelPrefab;
        [SerializeField] private GameObject crossPrefab;
        [SerializeField] private GameObject crystalModelPrefab;

        [Header("Resource SOs")]
        [SerializeField] private ResourceNodeData soTree;
        [SerializeField] private ResourceNodeData soCoal;
        [SerializeField] private ResourceNodeData soIron;
        [SerializeField] private ResourceNodeData soCrystal;

        private const float ChunkLength = 120f;
        private readonly Dictionary<int, GameObject> activeChunks = new Dictionary<int, GameObject>();
        private readonly List<RouteStopData> routeStops = new List<RouteStopData>();
        private readonly List<GameObject> spawnedStops = new List<GameObject>();

        public IReadOnlyList<RouteStopData> RouteStops => routeStops;
        public float TotalRouteDistance => config != null ? config.totalRouteDistance : 4500f;

        public void InitializeRefs(
            GameBalanceConfig balanceConfig, TrainController tc, BloodMoonSpawner bms,
            Material mGnd, Material mRl, Material mBal, Material mT, Material mCo, Material mIr, Material mCr, Material mRk,
            List<GameObject> trees, List<GameObject> rocks,
            GameObject cratePf, GameObject tentPf, GameObject firePf, GameObject barrelPf, GameObject crossPf, GameObject crysModel,
            ResourceNodeData treeData, ResourceNodeData coalData, ResourceNodeData ironData, ResourceNodeData crystalData)
        {
            config = balanceConfig;
            trainController = tc;
            spawner = bms;
            matGround = mGnd; matRail = mRl; matBallast = mBal; matTie = mT;
            matCoal = mCo; matIron = mIr; matCrystal = mCr; matRock = mRk;
            treePrefabs = trees ?? new List<GameObject>();
            rockPrefabs = rocks ?? new List<GameObject>();
            cratePrefab = cratePf; tentPrefab = tentPf; campfirePrefab = firePf;
            oilBarrelPrefab = barrelPf; crossPrefab = crossPf; crystalModelPrefab = crysModel;
            soTree = treeData; soCoal = coalData; soIron = ironData; soCrystal = crystalData;
        }

        private void Start()
        {
            if (trainController == null) trainController = FindObjectOfType<TrainController>();
            if (spawner == null) spawner = FindObjectOfType<BloodMoonSpawner>();
            if (stationArrival == null) stationArrival = FindObjectOfType<StationArrivalController>();
            GenerateRoutePlan();
            UpdateChunksAndStops();
        }

        private void Update()
        {
            UpdateChunksAndStops();
        }

        private void GenerateRoutePlan()
        {
            routeStops.Clear();
            float firstZ = config != null ? config.firstStopDistance : 160f;
            float minInt = config != null ? config.stopIntervalMin : 240f;
            float maxInt = config != null ? config.stopIntervalMax : 340f;
            float totalDist = TotalRouteDistance;

            System.Random rng = new System.Random(4042);
            float z = firstZ;
            int idx = 0;

            while (z < totalDist - 120f)
            {
                StopType st;
                if (idx == 0) st = StopType.ResourceClearing;
                else if (idx == 1) st = StopType.AbandonedVillage;
                else if (idx == 2) st = StopType.SafeOutpost;
                else
                {
                    int r = rng.Next(0, 10);
                    st = r < 4 ? StopType.ResourceClearing : (r < 8 ? StopType.AbandonedVillage : StopType.SafeOutpost);
                }

                routeStops.Add(new RouteStopData
                {
                    index = idx,
                    stopType = st,
                    zPosition = z,
                    spawned = false,
                    cleared = false
                });

                idx++;
                z += minInt + (float)rng.NextDouble() * (maxInt - minInt);
            }
        }

        private void UpdateChunksAndStops()
        {
            float trainZ = trainController != null ? trainController.transform.position.z : 0f;

            // 1. Dynamic endless track chunks starting after initial static block (chunk 1 starts at Z=120..240)
            // Keep static Stage 1 starting area (-60..120) untouched; spawn chunks from index 1 onward,
            // wait: if static rails go up to 980, let's spawn dynamic chunks from Z >= 960 OR replace static track?
            // Actually spawning dynamic forest/stops from 120m+ and rails from 960m+ (or replacing static rails beyond 120m) is super clean!
            // Let's spawn track chunks for chunkIdx >= 8 (Z >= 960) so there is zero overlap with static 0..960 rails,
            // while spawning stops at every RouteStopData along the entire 4500m route!
            int minChunk = Mathf.Max(8, Mathf.FloorToInt((trainZ - 180f) / ChunkLength));
            int maxChunk = Mathf.Max(8, Mathf.FloorToInt((trainZ + 320f) / ChunkLength));

            for (int c = minChunk; c <= maxChunk; c++)
            {
                if (!activeChunks.ContainsKey(c))
                {
                    activeChunks[c] = SpawnTrackChunk(c);
                }
            }

            List<int> toRemove = new List<int>();
            foreach (var kv in activeChunks)
            {
                if (kv.Key < minChunk - 1)
                {
                    if (kv.Value != null) Destroy(kv.Value);
                    toRemove.Add(kv.Key);
                }
            }
            foreach (int k in toRemove) activeChunks.Remove(k);

            // 2. Spawn upcoming stops & check SafeOutpost proximity
            bool inSafeZone = false;
            RouteStopData nextStop = null;

            foreach (var stop in routeStops)
            {
                if (!stop.spawned && stop.zPosition <= trainZ + 220f && stop.zPosition >= trainZ - 80f)
                {
                    stop.spawned = true;
                    SpawnStopNode(stop);
                }

                if (stop.stopType == StopType.SafeOutpost && Mathf.Abs(trainZ - stop.zPosition) <= 45f)
                {
                    inSafeZone = true;
                }

                if (nextStop == null && stop.zPosition > trainZ - 15f)
                {
                    nextStop = stop;
                }
            }

            if (stationArrival != null && stationArrival.IsStationSafeZoneActive)
            {
                inSafeZone = true;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.IsInSafeOutpost = inSafeZone;
            }

            // 3. Notify HUD/Map
            float progress = Mathf.Clamp01(trainZ / Mathf.Max(1f, TotalRouteDistance));
            string nextInfo = nextStop != null
                ? $"{FormatStopName(nextStop.stopType)} ({Mathf.Max(0f, nextStop.zPosition - trainZ):0}m)"
                : "Final Approach (Day 5 Gate)";
            EventBus.RaiseRouteUpdated(progress, trainZ, nextInfo, inSafeZone);
        }

        private string FormatStopName(StopType st)
        {
            switch (st)
            {
                case StopType.ResourceClearing: return "Resource Clearing";
                case StopType.AbandonedVillage: return "Abandoned Village";
                case StopType.SafeOutpost: return "Safe Outpost";
                default: return "Stop";
            }
        }

        private GameObject SpawnTrackChunk(int chunkIdx)
        {
            float zStart = chunkIdx * ChunkLength;
            float zCenter = zStart + ChunkLength * 0.5f;
            GameObject chunk = new GameObject($"TrackChunk_{chunkIdx}");
            chunk.transform.SetParent(transform, false);

            // Flat central track & stop clearing ground (|X| <= 14m)
            GameObject gnd = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gnd.name = "ChunkGround";
            gnd.transform.SetParent(chunk.transform, false);
            gnd.transform.position = new Vector3(0f, -0.5f, zCenter);
            gnd.transform.localScale = new Vector3(28f, 1f, ChunkLength);
            if (matGround != null) gnd.GetComponent<Renderer>().sharedMaterial = matGround;

            // Sloped valley hillsides on both sides (|X| = 14..170m)
            CreateValleySlopeMesh(chunk.transform, -1, zStart, 14f, 170f);
            CreateValleySlopeMesh(chunk.transform, 1, zStart, 14f, 170f);

            // Rails & Ballast
            GameObject lr = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lr.transform.SetParent(chunk.transform, false);
            lr.transform.position = new Vector3(-1.05f, 0.12f, zCenter);
            lr.transform.localScale = new Vector3(0.14f, 0.16f, ChunkLength);
            if (matRail != null) lr.GetComponent<Renderer>().sharedMaterial = matRail;

            GameObject rr = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rr.transform.SetParent(chunk.transform, false);
            rr.transform.position = new Vector3(1.05f, 0.12f, zCenter);
            rr.transform.localScale = new Vector3(0.14f, 0.16f, ChunkLength);
            if (matRail != null) rr.GetComponent<Renderer>().sharedMaterial = matRail;

            GameObject bal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bal.transform.SetParent(chunk.transform, false);
            bal.transform.position = new Vector3(0f, 0.01f, zCenter);
            bal.transform.localScale = new Vector3(3.8f, 0.04f, ChunkLength);
            if (matBallast != null) bal.GetComponent<Renderer>().sharedMaterial = matBallast;
            Destroy(bal.GetComponent<Collider>());

            for (float z = zStart; z < zStart + ChunkLength; z += 2.5f)
            {
                GameObject tie = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tie.transform.SetParent(chunk.transform, false);
                tie.transform.position = new Vector3(0f, 0.04f, z);
                tie.transform.localScale = new Vector3(2.9f, 0.08f, 0.32f);
                if (matTie != null) tie.GetComponent<Renderer>().sharedMaterial = matTie;
                Destroy(tie.GetComponent<Collider>());
            }

            // Procedural misty Pine Forest Valley along chunk
            System.Random rng = new System.Random(chunkIdx * 97 + 13);

            // 1. Multi-layered tall / small / dead pine trees on both valley sides
            if (treePrefabs.Count > 0)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    // Near-mid dense tree belt (|X| = 9..28m)
                    for (int i = 0; i < 12; i++)
                    {
                        float x = side * (9.5f + (float)rng.NextDouble() * 19f);
                        float z = zStart + (float)rng.NextDouble() * ChunkLength;
                        float y = EvaluateValleyHeight(x, z) - 0.12f;
                        float sc = 0.85f + (float)rng.NextDouble() * 0.55f;
                        GameObject pf = treePrefabs[rng.Next(treePrefabs.Count)];
                        if (pf == null) continue;
                        GameObject t = Instantiate(pf, new Vector3(x, y, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), chunk.transform);
                        t.transform.localScale = Vector3.one * sc;
                    }

                    // Upper valley slope skyline belt (|X| = 29..82m)
                    for (int i = 0; i < 10; i++)
                    {
                        float x = side * (29f + (float)rng.NextDouble() * 53f);
                        float z = zStart + (float)rng.NextDouble() * ChunkLength;
                        float y = EvaluateValleyHeight(x, z) - 0.18f;
                        float sc = 1.0f + (float)rng.NextDouble() * 0.65f;
                        GameObject pf = treePrefabs[rng.Next(treePrefabs.Count)];
                        if (pf == null) continue;
                        GameObject t = Instantiate(pf, new Vector3(x, y, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), chunk.transform);
                        t.transform.localScale = Vector3.one * sc;
                    }
                }
            }

            // 2. Mossy boulders half-buried along forest edge & lower slopes
            if (rockPrefabs.Count > 0)
            {
                for (int i = 0; i < 6; i++)
                {
                    int side = (i % 2 == 0) ? 1 : -1;
                    float x = side * (8.5f + (float)rng.NextDouble() * 24f);
                    float z = zStart + (float)rng.NextDouble() * ChunkLength;
                    float y = EvaluateValleyHeight(x, z) - 0.5f;
                    GameObject rPf = rockPrefabs[rng.Next(rockPrefabs.Count)];
                    if (rPf == null) continue;
                    GameObject rock = Instantiate(rPf, new Vector3(x, y, z), Quaternion.Euler((float)rng.NextDouble() * 14f - 7f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 14f - 7f), chunk.transform);
                    float sc = 0.65f + (float)rng.NextDouble() * 0.7f;
                    rock.transform.localScale = Vector3.one * sc;
                }
            }

            // 3. Fallen mossy logs & dry branches near ground (CastShadows Off for branches)
            if (fallenLogPrefabs != null && fallenLogPrefabs.Count > 0)
            {
                for (int i = 0; i < 5; i++)
                {
                    int side = (i % 2 == 0) ? 1 : -1;
                    float x = side * (7.5f + (float)rng.NextDouble() * 16f);
                    float z = zStart + (float)rng.NextDouble() * ChunkLength;
                    float y = EvaluateValleyHeight(x, z) + 0.12f;
                    GameObject lPf = fallenLogPrefabs[rng.Next(fallenLogPrefabs.Count)];
                    if (lPf == null) continue;
                    GameObject log = Instantiate(lPf, new Vector3(x, y, z), Quaternion.Euler(84f + (float)rng.NextDouble() * 10f, (float)rng.NextDouble() * 360f, 0f), chunk.transform);
                    float sc = 0.45f + (float)rng.NextDouble() * 0.35f;
                    log.transform.localScale = Vector3.one * sc;
                    StripColliders(log);
                }
            }

            if (branchPrefabs != null && branchPrefabs.Count > 0)
            {
                for (int i = 0; i < 12; i++)
                {
                    int side = (i % 2 == 0) ? 1 : -1;
                    float x = side * (5.5f + (float)rng.NextDouble() * 14f);
                    float z = zStart + (float)rng.NextDouble() * ChunkLength;
                    float y = EvaluateValleyHeight(x, z) + 0.04f;
                    GameObject bPf = branchPrefabs[rng.Next(branchPrefabs.Count)];
                    if (bPf == null) continue;
                    GameObject br = Instantiate(bPf, new Vector3(x, y, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 16f - 8f), chunk.transform);
                    float sc = 1.0f + (float)rng.NextDouble() * 1.1f;
                    br.transform.localScale = Vector3.one * sc;
                    DisableShadows(br);
                }
            }

            // 4. Low ground ferns (CastShadows Off to protect RTX 3050 FPS)
            if (fernPrefabs != null && fernPrefabs.Count > 0)
            {
                for (int i = 0; i < 16; i++)
                {
                    int side = (i % 2 == 0) ? 1 : -1;
                    float x = side * (6.2f + (float)rng.NextDouble() * 18f);
                    float z = zStart + (float)rng.NextDouble() * ChunkLength;
                    float y = EvaluateValleyHeight(x, z);
                    GameObject fPf = fernPrefabs[rng.Next(fernPrefabs.Count)];
                    if (fPf == null) continue;
                    GameObject fern = Instantiate(fPf, new Vector3(x, y, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), chunk.transform);
                    float sc = 0.85f + (float)rng.NextDouble() * 0.65f;
                    fern.transform.localScale = Vector3.one * sc;
                    DisableShadows(fern);
                }
            }

            return chunk;
        }

        public static float EvaluateValleyHeight(float x, float z)
        {
            float absX = Mathf.Abs(x);
            if (absX <= 14f) return 0f;

            float t = Mathf.Clamp01((absX - 14f) / 96f);
            float slope = t * t * (3f - 2f * t);
            float ridge = 18f + 9f * Mathf.Sin(z * 0.021f + (x > 0 ? 0.5f : 2.3f))
                              + 5f * Mathf.Cos(absX * 0.045f + z * 0.015f);
            return Mathf.Max(0f, slope * ridge);
        }

        private void CreateValleySlopeMesh(Transform parent, int side, float zStart, float minAbsX, float maxAbsX)
        {
            const int cols = 6;
            const int rows = 7;
            Mesh m = new Mesh { name = side < 0 ? "LeftValleySlope" : "RightValleySlope" };

            Vector3[] verts = new Vector3[cols * rows];
            Vector2[] uvs = new Vector2[cols * rows];
            int[] tris = new int[(cols - 1) * (rows - 1) * 6];

            for (int r = 0; r < rows; r++)
            {
                float vz = zStart + (r / (float)(rows - 1)) * ChunkLength;
                float vCoord = (r / (float)(rows - 1));
                for (int c = 0; c < cols; c++)
                {
                    float uFrac = c / (float)(cols - 1);
                    float ax = Mathf.Lerp(minAbsX, maxAbsX, uFrac);
                    float wx = side * ax;
                    float wy = EvaluateValleyHeight(wx, vz);
                    int idx = r * cols + c;
                    verts[idx] = new Vector3(wx, wy, vz);
                    uvs[idx] = new Vector2(ax / 260f, vCoord);
                }
            }

            int ti = 0;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int i0 = r * cols + c;
                    int i1 = i0 + 1;
                    int i2 = i0 + cols;
                    int i3 = i2 + 1;

                    if (side > 0)
                    {
                        tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                        tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                    }
                    else
                    {
                        tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i2;
                        tris[ti++] = i1; tris[ti++] = i3; tris[ti++] = i2;
                    }
                }
            }

            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();

            GameObject go = new GameObject(m.name);
            go.transform.SetParent(parent, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (matGround != null) mr.sharedMaterial = matGround;
            MeshCollider mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = m;
        }

        private void DisableShadows(GameObject go)
        {
            if (go == null) return;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void SpawnStopNode(RouteStopData stop)
        {
            GameObject root = new GameObject($"Stop_{stop.index}_{stop.stopType}");
            root.transform.position = new Vector3(0f, 0f, stop.zPosition);
            spawnedStops.Add(root);

            float side = (stop.index % 2 == 0) ? 1f : -1f;
            Vector3 campCenter = new Vector3(side * 10.5f, 0f, stop.zPosition);

            // Trackside wooden warning signpost
            GameObject sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.name = "StopMarkerPost";
            sign.transform.SetParent(root.transform, false);
            sign.transform.position = new Vector3(side * 3.4f, 1.3f, stop.zPosition - 12f);
            sign.transform.localScale = new Vector3(0.25f, 2.6f, 0.25f);
            if (matTie != null) sign.GetComponent<Renderer>().sharedMaterial = matTie;

            if (stop.stopType == StopType.ResourceClearing)
            {
                SpawnClearingStop(root.transform, campCenter, stop.index);
            }
            else if (stop.stopType == StopType.AbandonedVillage)
            {
                SpawnAbandonedVillageStop(root.transform, campCenter, stop.index);
            }
            else
            {
                SpawnSafeOutpostStop(root.transform, campCenter, stop.index);
            }
        }

        private void SpawnClearingStop(Transform parent, Vector3 center, int seed)
        {
            int resLayer = LayerMask.NameToLayer("Resource");
            // 4 Pine trees + 2 Coal + 2 Iron + 1 Crystal
            for (int i = 0; i < 4; i++)
            {
                if (treePrefabs.Count == 0 || soTree == null) break;
                Vector3 pos = center + new Vector3(Mathf.Cos(i * 1.5f) * 5.5f, 0f, Mathf.Sin(i * 1.5f) * 9f);
                GameObject pf = treePrefabs[i % treePrefabs.Count];
                GameObject tree = Instantiate(pf, pos, Quaternion.Euler(0f, i * 60f, 0f), parent);
                SetLayerRecursive(tree, resLayer);
                if (tree.GetComponent<Collider>() == null && tree.GetComponentInChildren<Collider>() == null)
                {
                    CapsuleCollider cc = tree.AddComponent<CapsuleCollider>();
                    cc.center = new Vector3(0f, 2.1f, 0f);
                    cc.radius = 0.65f; cc.height = 4.4f;
                }
                tree.AddComponent<ResourceNode>().Initialize(soTree);
            }

            SpawnOreNode(parent, center + new Vector3(-2.5f, 0f, -4f), soCoal, matCoal, resLayer);
            SpawnOreNode(parent, center + new Vector3(2.8f, 0f, 4f), soCoal, matCoal, resLayer);
            SpawnOreNode(parent, center + new Vector3(-2.0f, 0f, 6f), soIron, matIron, resLayer);
            SpawnOreNode(parent, center + new Vector3(3.2f, 0f, -6f), soIron, matIron, resLayer);

            if (crystalModelPrefab != null && soCrystal != null)
            {
                GameObject crys = new GameObject("Clearing_BlueCrystal");
                crys.layer = resLayer;
                crys.transform.SetParent(parent, false);
                crys.transform.position = center + new Vector3(0f, 0f, 0f);
                BoxCollider bc = crys.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.9f, 0f); bc.size = new Vector3(1.6f, 1.9f, 1.6f);
                GameObject vis = Instantiate(crystalModelPrefab, crys.transform);
                foreach (MeshRenderer mr in vis.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.gameObject.layer = resLayer;
                    mr.sharedMaterial = mr.name == "Crystal" ? matCrystal : matRock;
                }
                crys.AddComponent<ResourceNode>().Initialize(soCrystal);
            }
        }

        private void SpawnOreNode(Transform parent, Vector3 pos, ResourceNodeData data, Material seamMat, int resLayer)
        {
            if (data == null) return;
            GameObject node = new GameObject($"Stop_{data.resourceType}");
            node.layer = resLayer;
            node.transform.SetParent(parent, false);
            node.transform.position = pos;
            BoxCollider bc = node.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.55f, 0f);
            bc.size = new Vector3(1.7f, 1.2f, 1.7f);

            if (rockPrefabs.Count > 0 && rockPrefabs[0] != null)
            {
                GameObject r = Instantiate(rockPrefabs[0], node.transform);
                r.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                r.transform.localScale = new Vector3(0.36f, 0.34f, 0.36f);
                StripColliders(r);
                SetLayerRecursive(r, resLayer);
            }
            GameObject seam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seam.layer = resLayer;
            seam.transform.SetParent(node.transform, false);
            seam.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            seam.transform.localRotation = Quaternion.Euler(20f, 35f, -15f);
            seam.transform.localScale = new Vector3(0.65f, 0.55f, 0.65f);
            if (seamMat != null) seam.GetComponent<Renderer>().sharedMaterial = seamMat;
            Destroy(seam.GetComponent<Collider>());

            node.AddComponent<ResourceNode>().Initialize(data);
        }

        private void SpawnAbandonedVillageStop(Transform parent, Vector3 center, int seed)
        {
            if (tentPrefab != null)
            {
                Instantiate(tentPrefab, center + new Vector3(0f, 0f, -5f), Quaternion.Euler(0f, 35f, 0f), parent);
                Instantiate(tentPrefab, center + new Vector3(2.5f, 0f, 5f), Quaternion.Euler(0f, -110f, 0f), parent);
            }
            if (campfirePrefab != null)
            {
                Instantiate(campfirePrefab, center + new Vector3(-1.5f, 0.1f, 0f), Quaternion.identity, parent);
            }
            if (crossPrefab != null)
            {
                Instantiate(crossPrefab, center + new Vector3(5.5f, 0f, -2f), Quaternion.Euler(0f, 15f, 0f), parent);
            }
            if (oilBarrelPrefab != null)
            {
                Instantiate(oilBarrelPrefab, center + new Vector3(-3.5f, 0f, 4f), Quaternion.identity, parent);
            }

            // Interactive Supply Chest
            GameObject chest = cratePrefab != null
                ? Instantiate(cratePrefab, center + new Vector3(0f, 0f, 0.5f), Quaternion.identity, parent)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);
            chest.name = "Abandoned_SupplyChest";
            chest.transform.SetParent(parent, false);
            chest.transform.position = center + new Vector3(0f, 0f, 0.5f);
            SetLayerRecursive(chest, LayerMask.NameToLayer("Interactable"));
            if (chest.GetComponent<Collider>() == null)
            {
                BoxCollider bc = chest.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.7f, 0f);
                bc.size = new Vector3(1.6f, 1.5f, 1.6f);
            }
            chest.AddComponent<SupplyChest>().Initialize(true);

            // Spawn 2 guarding zombies in abandoned village
            if (spawner != null)
            {
                spawner.SpawnZombie(center + new Vector3(4f, 0f, 2f));
                spawner.SpawnZombie(center + new Vector3(-4f, 0f, -6f));
            }
        }

        private void SpawnSafeOutpostStop(Transform parent, Vector3 center, int seed)
        {
            if (tentPrefab != null)
            {
                Instantiate(tentPrefab, center + new Vector3(1.5f, 0f, -4f), Quaternion.Euler(0f, -70f, 0f), parent);
            }
            if (campfirePrefab != null)
            {
                Instantiate(campfirePrefab, center + new Vector3(-1.5f, 0.1f, 0f), Quaternion.identity, parent);
            }
            if (cratePrefab != null)
            {
                Instantiate(cratePrefab, center + new Vector3(2.2f, 0f, 2.5f), Quaternion.identity, parent);
            }
            if (oilBarrelPrefab != null)
            {
                Instantiate(oilBarrelPrefab, center + new Vector3(-2.5f, 0f, 3.0f), Quaternion.identity, parent);
            }

            // Bright warm safe zone floodlight + SanityLightZone
            GameObject lightGo = new GameObject("OutpostSafeLight");
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.position = center + new Vector3(0f, 4.2f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 24f;
            l.intensity = 6f;
            l.color = new Color(1.0f, 0.85f, 0.55f);
            SanityLightZone sz = lightGo.AddComponent<SanityLightZone>();
            sz.SetRadius(22f);

            // Trader kiosk
            GameObject trader = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trader.name = "Outpost_Trader";
            trader.layer = LayerMask.NameToLayer("Interactable");
            trader.transform.SetParent(parent, false);
            trader.transform.position = center + new Vector3(-2.2f, 1.0f, -2.0f);
            trader.transform.localScale = new Vector3(1.2f, 2.0f, 1.2f);
            if (matTie != null) trader.GetComponent<Renderer>().sharedMaterial = matTie;
            trader.AddComponent<OutpostTrader>();
        }

        private void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null || layer < 0) return;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
        }

        private void StripColliders(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                Destroy(c);
        }
    }
}
