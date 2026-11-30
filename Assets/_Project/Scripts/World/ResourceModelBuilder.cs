using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;

namespace TrainSimulator.World
{
    /// <summary>
    /// Builds sculpted 3D Rock, Ore Vein (Coal / Iron Ore), Crystal Cluster,
    /// and Raw Material models (replacing primitive Cube placeholders).
    /// Runs automatically at runtime on scene ResourceNodes and can also be called
    /// by Editor tools to bake prefabs into Assets/_Project/Prefabs/Materials/.
    /// </summary>
    public static class ResourceModelBuilder
    {
        private static Mesh rockMeshA;
        private static Mesh rockMeshB;
        private static Mesh rockMeshC;
        private static Mesh oreChunkMesh;
        private static Mesh crystalShardMesh;
        private static Mesh ingotMesh;

        private static Material matRock;
        private static Material matDarkStone;
        private static Material matCoal;
        private static Material matIronOre;
        private static Material matIronIngot;
        private static Material matBlueCrystal;
        private static Material matBloodCrystal;
        private static Material matWoodLog;
        private static Material matScrap;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            rockMeshA = null;
            rockMeshB = null;
            rockMeshC = null;
            oreChunkMesh = null;
            crystalShardMesh = null;
            ingotMesh = null;
            matRock = null;
            matDarkStone = null;
            matCoal = null;
            matIronOre = null;
            matIronIngot = null;
            matBlueCrystal = null;
            matBloodCrystal = null;
            matWoodLog = null;
            matScrap = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RuntimeUpgradeSceneResources()
        {
            UpgradeAllSceneResourceNodes();
        }

        public static void EnsureAssets()
        {
            if (rockMeshA == null) rockMeshA = ProceduralMeshFactory.CreateRockBoulderMesh(101, 0.95f, new Vector3(1.15f, 0.78f, 1.0f));
            if (rockMeshB == null) rockMeshB = ProceduralMeshFactory.CreateRockBoulderMesh(207, 0.85f, new Vector3(1.0f, 0.92f, 1.22f));
            if (rockMeshC == null) rockMeshC = ProceduralMeshFactory.CreateRockBoulderMesh(319, 0.78f, new Vector3(1.25f, 0.68f, 0.92f));
            if (oreChunkMesh == null) oreChunkMesh = ProceduralMeshFactory.CreateRockBoulderMesh(509, 0.34f, new Vector3(1.05f, 1.15f, 0.88f));
            if (crystalShardMesh == null) crystalShardMesh = ProceduralMeshFactory.CreateCrystalShardMesh(0.24f, 1.45f, 6);
            if (ingotMesh == null) ingotMesh = ProceduralMeshFactory.CreateIngotMesh(new Vector3(0.42f, 0.16f, 0.22f));

            if (matRock == null)
                matRock = FindMaterial("Mat_Rock") ?? ProceduralMeshFactory.CreateURPLitMaterial("Mat_Rock_Gen", new Color(0.38f, 0.37f, 0.35f), 0.05f, 0.22f);
            if (matDarkStone == null)
                matDarkStone = ProceduralMeshFactory.CreateURPLitMaterial("Mat_DarkStone_Gen", new Color(0.22f, 0.23f, 0.24f), 0.08f, 0.28f);
            if (matCoal == null)
                matCoal = FindMaterial("Mat_CoalOre") ?? ProceduralMeshFactory.CreateURPLitMaterial("Mat_CoalOre_Gen", new Color(0.08f, 0.09f, 0.11f), 0.35f, 0.62f);
            if (matIronOre == null)
                matIronOre = FindMaterial("Mat_IronOre") ?? ProceduralMeshFactory.CreateURPLitMaterial("Mat_IronOre_Gen", new Color(0.48f, 0.43f, 0.38f), 0.72f, 0.55f);
            if (matIronIngot == null)
                matIronIngot = ProceduralMeshFactory.CreateURPLitMaterial("Mat_IronIngot_Gen", new Color(0.68f, 0.72f, 0.76f), 0.88f, 0.65f);
            if (matBlueCrystal == null)
                matBlueCrystal = FindMaterial("Mat_BlueCrystal") ?? ProceduralMeshFactory.CreateURPLitMaterial("Mat_BlueCrystal_Gen", new Color(0.22f, 0.78f, 1.0f), 0.25f, 0.88f, null, null, new Color(0.18f, 0.72f, 1.0f) * 1.8f);
            if (matBloodCrystal == null)
                matBloodCrystal = ProceduralMeshFactory.CreateURPLitMaterial("Mat_BloodCrystal_Gen", new Color(0.82f, 0.10f, 0.16f), 0.25f, 0.88f, null, null, new Color(1.2f, 0.12f, 0.18f));
            if (matWoodLog == null)
                matWoodLog = FindMaterial("Mat_Wood") ?? ProceduralMeshFactory.CreateURPLitMaterial("Mat_WoodLog_Gen", new Color(0.36f, 0.23f, 0.13f), 0.02f, 0.22f);
            if (matScrap == null)
                matScrap = FindMaterial("Mat_TrainIron") ?? ProceduralMeshFactory.CreateURPLitMaterial("Mat_ScrapMetal_Gen", new Color(0.34f, 0.32f, 0.30f), 0.75f, 0.38f);
        }

        private static Material FindMaterial(string matName)
        {
            Material[] mats = Resources.FindObjectsOfTypeAll<Material>();
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name == matName)
                    return mats[i];
            }
            return null;
        }

        public static void UpgradeAllSceneResourceNodes()
        {
            EnsureAssets();
            ResourceNode[] nodes = Object.FindObjectsByType<ResourceNode>(FindObjectsInactive.Include);
            for (int i = 0; i < nodes.Length; i++)
            {
                ResourceNode node = nodes[i];
                if (node == null || node.Data == null) continue;
                if (node.transform.Find("SculptedResourceVisual") != null) continue;

                ResourceType rt = node.Data.resourceType;
                if (rt == ResourceType.Coal || rt == ResourceType.IronOre || rt == ResourceType.BlueCrystal)
                {
                    UpgradeOreOrCrystalNode(node.gameObject, rt);
                }
            }
        }

        public static void UpgradeOreOrCrystalNode(GameObject nodeRoot, ResourceType type)
        {
            if (nodeRoot == null) return;
            EnsureAssets();

            int resLayer = nodeRoot.layer;

            // Remove primitive cube shards on existing BlueCrystal / Ore nodes while keeping colliders & Lights
            var toRemove = new List<GameObject>();
            foreach (Transform ch in nodeRoot.transform)
            {
                if (ch.name.StartsWith("CrystalShard") || ch.name == "SculptedResourceVisual")
                {
                    toRemove.Add(ch.gameObject);
                }
                else
                {
                    MeshFilter mf = ch.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Cube")
                        toRemove.Add(ch.gameObject);
                }
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (Application.isPlaying) Object.Destroy(toRemove[i]);
                else Object.DestroyImmediate(toRemove[i]);
            }

            GameObject vis = new GameObject("SculptedResourceVisual");
            vis.transform.SetParent(nodeRoot.transform, false);
            vis.layer = resLayer;

            if (type == ResourceType.BlueCrystal)
            {
                BuildCrystalNodeVisual(vis.transform, resLayer);
            }
            else if (type == ResourceType.Coal)
            {
                BuildOreBoulderVisual(vis.transform, matDarkStone, matCoal, resLayer, seedOffset: 11);
            }
            else if (type == ResourceType.IronOre)
            {
                BuildOreBoulderVisual(vis.transform, matRock, matIronOre, resLayer, seedOffset: 37);
            }
        }

        public static void BuildRockBoulderVisual(Transform parent, int variant, int layer = 0)
        {
            EnsureAssets();
            Mesh m = variant % 3 == 0 ? rockMeshA : (variant % 3 == 1 ? rockMeshB : rockMeshC);
            GameObject stone = new GameObject("RockBoulder");
            stone.transform.SetParent(parent, false);
            stone.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            stone.layer = layer;
            stone.AddComponent<MeshFilter>().sharedMesh = m;
            stone.AddComponent<MeshRenderer>().sharedMaterial = variant % 2 == 0 ? matRock : matDarkStone;
        }

        public static void BuildOreBoulderVisual(Transform parent, Material baseRockMat, Material oreSeamMat, int layer, int seedOffset)
        {
            EnsureAssets();

            // Base stone boulder
            GameObject baseStone = new GameObject("OreBaseRock");
            baseStone.transform.SetParent(parent, false);
            baseStone.transform.localPosition = new Vector3(0f, 0.32f, 0f);
            baseStone.transform.localRotation = Quaternion.Euler(0f, seedOffset * 23f, 0f);
            baseStone.layer = layer;
            baseStone.AddComponent<MeshFilter>().sharedMesh = (seedOffset % 2 == 0) ? rockMeshA : rockMeshB;
            baseStone.AddComponent<MeshRenderer>().sharedMaterial = baseRockMat;

            // Secondary side rock
            GameObject sideStone = new GameObject("OreSideRock");
            sideStone.transform.SetParent(parent, false);
            sideStone.transform.localPosition = new Vector3(0.42f, 0.20f, -0.25f);
            sideStone.transform.localRotation = Quaternion.Euler(12f, seedOffset * 47f, -8f);
            sideStone.transform.localScale = Vector3.one * 0.62f;
            sideStone.layer = layer;
            sideStone.AddComponent<MeshFilter>().sharedMesh = rockMeshC;
            sideStone.AddComponent<MeshRenderer>().sharedMaterial = baseRockMat;

            // Protruding faceted ore chunks
            Vector3[] chunkPositions =
            {
                new Vector3(0.05f, 0.78f, 0.12f),
                new Vector3(-0.36f, 0.56f, -0.18f),
                new Vector3(0.34f, 0.48f, 0.30f),
                new Vector3(-0.12f, 0.64f, 0.44f),
                new Vector3(0.28f, 0.62f, -0.34f)
            };
            Vector3[] chunkRotations =
            {
                new Vector3(15f, 20f, -10f),
                new Vector3(-25f, 75f, 18f),
                new Vector3(22f, -40f, 30f),
                new Vector3(38f, 120f, -15f),
                new Vector3(-18f, -110f, 25f)
            };

            for (int i = 0; i < chunkPositions.Length; i++)
            {
                GameObject chunk = new GameObject($"OreChunk_{i}");
                chunk.transform.SetParent(parent, false);
                chunk.transform.localPosition = chunkPositions[i];
                chunk.transform.localRotation = Quaternion.Euler(chunkRotations[i]);
                chunk.transform.localScale = Vector3.one * (0.72f + (i % 3) * 0.16f);
                chunk.layer = layer;
                chunk.AddComponent<MeshFilter>().sharedMesh = oreChunkMesh;
                chunk.AddComponent<MeshRenderer>().sharedMaterial = oreSeamMat;
            }
        }

        public static void BuildCrystalNodeVisual(Transform parent, int layer)
        {
            EnsureAssets();

            // Dark rock pedestal
            GameObject baseRock = new GameObject("CrystalBaseRock");
            baseRock.transform.SetParent(parent, false);
            baseRock.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            baseRock.transform.localScale = new Vector3(0.95f, 0.65f, 0.95f);
            baseRock.layer = layer;
            baseRock.AddComponent<MeshFilter>().sharedMesh = rockMeshB;
            baseRock.AddComponent<MeshRenderer>().sharedMaterial = matDarkStone;

            // Cluster of 5 angled hexagonal crystal spires
            (Vector3 pos, Vector3 rot, Vector3 scl)[] spires =
            {
                (new Vector3(0f, 0.30f, 0f), new Vector3(4f, 12f, -5f), new Vector3(1.1f, 1.25f, 1.1f)),
                (new Vector3(0.28f, 0.24f, 0.16f), new Vector3(22f, 55f, -24f), new Vector3(0.85f, 0.92f, 0.85f)),
                (new Vector3(-0.26f, 0.24f, 0.14f), new Vector3(18f, -65f, 22f), new Vector3(0.80f, 0.86f, 0.80f)),
                (new Vector3(0.10f, 0.22f, -0.30f), new Vector3(-26f, 20f, -15f), new Vector3(0.76f, 0.78f, 0.76f)),
                (new Vector3(-0.22f, 0.20f, -0.22f), new Vector3(-20f, -35f, 28f), new Vector3(0.66f, 0.68f, 0.66f))
            };

            for (int i = 0; i < spires.Length; i++)
            {
                GameObject spire = new GameObject($"CrystalSpire_{i}");
                spire.transform.SetParent(parent, false);
                spire.transform.localPosition = spires[i].pos;
                spire.transform.localRotation = Quaternion.Euler(spires[i].rot);
                spire.transform.localScale = spires[i].scl;
                spire.layer = layer;
                spire.AddComponent<MeshFilter>().sharedMesh = crystalShardMesh;
                spire.AddComponent<MeshRenderer>().sharedMaterial = matBlueCrystal;
            }
        }

        public static GameObject CreateMaterialPickupObject(string name, ResourceType type)
        {
            EnsureAssets();
            GameObject root = new GameObject(name);

            switch (type)
            {
                case ResourceType.Wood:
                {
                    GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    log.name = "WoodLogMesh";
                    log.transform.SetParent(root.transform, false);
                    log.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                    log.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    log.transform.localScale = new Vector3(0.24f, 0.42f, 0.24f);
                    log.GetComponent<Renderer>().sharedMaterial = matWoodLog;
                    DestroyCollider(log);
                    BoxCollider bc = root.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.14f, 0f);
                    bc.size = new Vector3(0.85f, 0.28f, 0.28f);
                    break;
                }
                case ResourceType.Coal:
                {
                    GameObject lump = new GameObject("CoalChunkMesh");
                    lump.transform.SetParent(root.transform, false);
                    lump.transform.localPosition = new Vector3(0f, 0.16f, 0f);
                    lump.AddComponent<MeshFilter>().sharedMesh = oreChunkMesh;
                    lump.AddComponent<MeshRenderer>().sharedMaterial = matCoal;
                    SphereCollider sc = root.AddComponent<SphereCollider>();
                    sc.center = new Vector3(0f, 0.16f, 0f);
                    sc.radius = 0.28f;
                    break;
                }
                case ResourceType.IronOre:
                {
                    GameObject ore = new GameObject("IronOreChunkMesh");
                    ore.transform.SetParent(root.transform, false);
                    ore.transform.localPosition = new Vector3(0f, 0.18f, 0f);
                    ore.AddComponent<MeshFilter>().sharedMesh = oreChunkMesh;
                    ore.AddComponent<MeshRenderer>().sharedMaterial = matIronOre;
                    SphereCollider sc = root.AddComponent<SphereCollider>();
                    sc.center = new Vector3(0f, 0.18f, 0f);
                    sc.radius = 0.28f;
                    break;
                }
                case ResourceType.IronIngot:
                {
                    GameObject ingot = new GameObject("IronIngotMesh");
                    ingot.transform.SetParent(root.transform, false);
                    ingot.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                    ingot.AddComponent<MeshFilter>().sharedMesh = ingotMesh;
                    ingot.AddComponent<MeshRenderer>().sharedMaterial = matIronIngot;
                    BoxCollider bc = root.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.08f, 0f);
                    bc.size = new Vector3(0.44f, 0.18f, 0.24f);
                    break;
                }
                case ResourceType.BlueCrystal:
                {
                    GameObject crys = new GameObject("CrystalShardMesh");
                    crys.transform.SetParent(root.transform, false);
                    crys.transform.localPosition = Vector3.zero;
                    crys.transform.localScale = Vector3.one * 0.45f;
                    crys.AddComponent<MeshFilter>().sharedMesh = crystalShardMesh;
                    crys.AddComponent<MeshRenderer>().sharedMaterial = matBloodCrystal;
                    BoxCollider bc = root.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.32f, 0f);
                    bc.size = new Vector3(0.28f, 0.65f, 0.28f);
                    break;
                }
                default:
                {
                    BuildRockBoulderVisual(root.transform, 0, 0);
                    root.transform.localScale = Vector3.one * 0.45f;
                    SphereCollider sc = root.AddComponent<SphereCollider>();
                    sc.center = new Vector3(0f, 0.25f, 0f);
                    sc.radius = 0.4f;
                    break;
                }
            }

            return root;
        }

        private static void DestroyCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Object.Destroy(c);
                else Object.DestroyImmediate(c);
            }
        }
    }
}
