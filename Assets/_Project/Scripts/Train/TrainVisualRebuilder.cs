using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;

namespace TrainSimulator.Train
{
    /// <summary>
    /// Rebuilds the 3D visuals for the Locomotive (Đầu tàu), WorkshopCar (Toa tàu),
    /// CargoCar / Caboose (Đuôi tàu), and spawned BoxcarWagon instances so there are no
    /// placeholder cubes blocking interiors or flat untextured hulls.
    /// Safe to run both in Edit Mode (via Editor tool) and automatically at Runtime.
    /// </summary>
    public static class TrainVisualRebuilder
    {
        private static bool materialsCached;
        private static Material matIron;
        private static Material matDarkSteel;
        private static Material matBrass;
        private static Material matRoof;
        private static Material matFloor;
        private static Material matWood;
        private static Material matGlass;
        private static Material matWarmLamp;
        private static Material matRedTailGlow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            materialsCached = false;
            matIron = null;
            matDarkSteel = null;
            matBrass = null;
            matRoof = null;
            matFloor = null;
            matWood = null;
            matGlass = null;
            matWarmLamp = null;
            matRedTailGlow = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RuntimeUpgradeTrain()
        {
            UpgradeSceneTrainIfNeeded();
        }

        public static void UpgradeSceneTrainIfNeeded()
        {
            TrainController tc = Object.FindAnyObjectByType<TrainController>();
            if (tc == null) return;

            Transform loco = tc.transform.Find("Locomotive");
            bool hasCustomLoco = loco != null && loco.Find("CustomLocomotiveModel") != null;
            bool needsLoco = !hasCustomLoco && loco != null && (loco.Find("Locomotive_Placeholder") != null || loco.Find("Loco_VisualModel") == null);
            Transform workshop = tc.transform.Find("WorkshopCar");
            bool needsWorkshop = workshop != null && workshop.Find("Workshop_VisualModel") == null;
            Transform cargo = tc.transform.Find("CargoCar");
            bool hasCustomCargo = cargo != null && cargo.Find("CustomTailCarModel") != null;
            bool needsCargo = !hasCustomCargo && cargo != null && cargo.Find("CargoCar_VisualModel") == null;

            if (needsLoco || needsWorkshop || needsCargo)
            {
                EnsureMaterials();
                if (needsLoco) RebuildLocomotive(loco);
                if (needsWorkshop) RebuildWorkshopCar(workshop);
                if (needsCargo) RebuildCargoCaboose(cargo, tc.transform);
            }
        }

        public static void RebuildTrain(GameObject trainRoot)
        {
            if (trainRoot == null) return;
            EnsureMaterials();

            Transform loco = trainRoot.transform.Find("Locomotive");
            if (loco != null) RebuildLocomotive(loco);

            Transform workshop = trainRoot.transform.Find("WorkshopCar");
            if (workshop != null) RebuildWorkshopCar(workshop);

            Transform cargo = trainRoot.transform.Find("CargoCar");
            if (cargo != null) RebuildCargoCaboose(cargo, trainRoot.transform);
        }

        public static void UpgradeBoxcarIfNeeded(GameObject wagonRoot)
        {
            if (wagonRoot == null) return;
            Transform oldCube = wagonRoot.transform.Find("Model");
            Transform rebuilt = wagonRoot.transform.Find("Boxcar_VisualModel");
            if (rebuilt != null && oldCube == null) return;

            RebuildBoxcarWagon(wagonRoot);
        }

        private static void EnsureMaterials()
        {
            if (materialsCached && matIron != null) return;

            Material existingIron = FindMaterialInLoaded("Mat_TrainIron");
            Material existingBrass = FindMaterialInLoaded("Mat_TrainBrass");
            Material existingFloor = FindMaterialInLoaded("Mat_TrainFloor");
            Material existingRoof = FindMaterialInLoaded("Mat_TrainRoof");
            Material existingWood = FindMaterialInLoaded("Mat_Wood");
            Material existingGlass = FindMaterialInLoaded("Mat_Glass");
            Material existingLamp = FindMaterialInLoaded("Mat_WarmLamp");

            matIron = existingIron != null ? existingIron : ProceduralMeshFactory.CreateURPLitMaterial(
                "Mat_TrainIron_Gen", new Color(0.16f, 0.17f, 0.19f), 0.72f, 0.42f);
            matDarkSteel = ProceduralMeshFactory.CreateURPLitMaterial(
                "Mat_TrainDarkSteel_Gen", new Color(0.09f, 0.10f, 0.12f), 0.78f, 0.36f);
            matBrass = existingBrass != null ? existingBrass : ProceduralMeshFactory.CreateURPLitMaterial(
                "Mat_TrainBrass_Gen", new Color(0.76f, 0.56f, 0.22f), 0.85f, 0.62f);
            matRoof = existingRoof != null ? existingRoof : ProceduralMeshFactory.CreateURPLitMaterial(
                "Mat_TrainRoof_Gen", new Color(0.11f, 0.12f, 0.14f), 0.55f, 0.30f);
            matFloor = existingFloor != null ? existingFloor : ProceduralMeshFactory.CreateURPLitMaterial(
                "Mat_TrainFloor_Gen", new Color(0.28f, 0.19f, 0.12f), 0.05f, 0.25f);
            matWood = existingWood != null ? existingWood : ProceduralMeshFactory.CreateURPLitMaterial(
                "Mat_TrainWood_Gen", new Color(0.32f, 0.21f, 0.13f), 0.05f, 0.24f);
            matGlass = existingGlass != null ? existingGlass : ProceduralMeshFactory.CreateURPLitMaterial(
                "Mat_TrainGlass_Gen", new Color(0.45f, 0.62f, 0.72f, 0.45f), 0.1f, 0.85f);
            matWarmLamp = existingLamp != null ? existingLamp : ProceduralMeshFactory.CreateURPLitMaterial(
                "Mat_TrainWarmLamp_Gen", new Color(1f, 0.82f, 0.45f), 0f, 0.8f, null, null, new Color(1f, 0.72f, 0.32f) * 2.4f);
            matRedTailGlow = ProceduralMeshFactory.CreateURPLitMaterial(
                "Mat_TrainTailRed_Gen", new Color(0.92f, 0.14f, 0.12f), 0.1f, 0.7f, null, null, new Color(1f, 0.15f, 0.12f) * 2.6f);

            materialsCached = true;
        }

        private static Material FindMaterialInLoaded(string matName)
        {
            Material[] mats = Resources.FindObjectsOfTypeAll<Material>();
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name == matName)
                    return mats[i];
            }
            return null;
        }

        private static void ClearOldChild(Transform parent, string childName)
        {
            Transform t = parent.Find(childName);
            if (t != null)
            {
                if (Application.isPlaying) Object.Destroy(t.gameObject);
                else Object.DestroyImmediate(t.gameObject);
            }
        }

        // =====================================================================
        // 1. LOCOMOTIVE (ĐẦU TÀU)
        // =====================================================================

        private static void RebuildLocomotive(Transform loco)
        {
            ClearOldChild(loco, "Locomotive_Placeholder");
            ClearOldChild(loco, "Loco_VisualModel");

            GameObject root = new GameObject("Loco_VisualModel");
            root.transform.SetParent(loco, false);

            // Hide legacy crude boiler/smokestack primitives if replaced by detailed build
            DisableLegacyVisual(loco, "Loco_Boiler");
            DisableLegacyVisual(loco, "Loco_SteamDome");
            DisableLegacyVisual(loco, "Loco_Smokestack");
            DisableLegacyVisual(loco, "Loco_SmokestackRim");
            DisableLegacyVisual(loco, "Loco_HeadlightHousing");

            // Heavy steel chassis frame rails + deck
            Part("FrameRail_L", root.transform, PrimitiveType.Cube, new Vector3(-1.18f, 0.64f, 14.5f), new Vector3(0.24f, 0.42f, 13.8f), Quaternion.identity, matDarkSteel, true);
            Part("FrameRail_R", root.transform, PrimitiveType.Cube, new Vector3(1.18f, 0.64f, 14.5f), new Vector3(0.24f, 0.42f, 13.8f), Quaternion.identity, matDarkSteel, true);
            Part("FrontBufferBeam", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.68f, 21.1f), new Vector3(3.35f, 0.44f, 0.42f), Quaternion.identity, matIron, true);
            Part("FrontBuffer_L", root.transform, PrimitiveType.Cylinder, new Vector3(-1.05f, 0.68f, 21.45f), new Vector3(0.32f, 0.24f, 0.32f), Quaternion.Euler(90f, 0f, 0f), matBrass, false);
            Part("FrontBuffer_R", root.transform, PrimitiveType.Cylinder, new Vector3(1.05f, 0.68f, 21.45f), new Vector3(0.32f, 0.24f, 0.32f), Quaternion.Euler(90f, 0f, 0f), matBrass, false);
            Part("FrontCouplerHook", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.66f, 21.65f), new Vector3(0.34f, 0.28f, 0.65f), Quaternion.identity, matDarkSteel, false);

            // Side running boards + safety handrails
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 1.48f;
                Part($"RunningBoard_{side}", root.transform, PrimitiveType.Cube, new Vector3(sx, 1.05f, 16.0f), new Vector3(0.55f, 0.10f, 9.2f), Quaternion.identity, matIron, true);
                Part($"Handrail_{side}", root.transform, PrimitiveType.Cylinder, new Vector3(side * 1.18f, 2.15f, 16.2f), new Vector3(0.05f, 4.4f, 0.05f), Quaternion.Euler(90f, 0f, 0f), matBrass, false);
                for (int p = 0; p < 4; p++)
                {
                    float pz = 12.6f + p * 2.4f;
                    Part($"HandrailPost_{side}_{p}", root.transform, PrimitiveType.Cylinder, new Vector3(side * 1.18f, 1.98f, pz), new Vector3(0.05f, 0.22f, 0.05f), Quaternion.Euler(0f, 0f, side * 35f), matDarkSteel, false);
                }

                // Steam Piston Cylinders & Connecting Drive Rods
                Part($"SteamCylinder_{side}", root.transform, PrimitiveType.Cylinder, new Vector3(side * 1.42f, 0.78f, 18.6f), new Vector3(0.76f, 1.15f, 0.76f), Quaternion.Euler(90f, 0f, 0f), matDarkSteel, true);
                Part($"CylinderCap_{side}", root.transform, PrimitiveType.Cylinder, new Vector3(side * 1.42f, 0.78f, 19.76f), new Vector3(0.80f, 0.06f, 0.80f), Quaternion.Euler(90f, 0f, 0f), matBrass, false);
                Part($"DriveRod_{side}", root.transform, PrimitiveType.Cube, new Vector3(side * 1.36f, 0.56f, 15.8f), new Vector3(0.10f, 0.14f, 5.4f), Quaternion.identity, matBrass, false);
            }

            // Main Boiler Barrel + Front Smokebox + Rear Firebox Jacket
            Part("Boiler_Barrel", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 2.02f, 15.8f), new Vector3(2.12f, 3.65f, 2.12f), Quaternion.Euler(90f, 0f, 0f), matIron, true);
            Part("Boiler_Smokebox", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 2.02f, 19.95f), new Vector3(2.18f, 1.05f, 2.18f), Quaternion.Euler(90f, 0f, 0f), matDarkSteel, true);
            Part("Smokebox_Door", root.transform, PrimitiveType.Sphere, new Vector3(0f, 2.02f, 20.95f), new Vector3(1.86f, 1.86f, 0.45f), Quaternion.identity, matDarkSteel, false);
            Part("Smokebox_StarWheel", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 2.02f, 21.22f), new Vector3(0.38f, 0.06f, 0.38f), Quaternion.Euler(90f, 0f, 0f), matBrass, false);
            Part("Smokebox_BarH", root.transform, PrimitiveType.Cube, new Vector3(0f, 2.02f, 21.18f), new Vector3(0.88f, 0.08f, 0.08f), Quaternion.identity, matBrass, false);

            // 4 Brass Boiler Bands
            float[] bandZ = { 13.1f, 14.9f, 16.7f, 18.5f };
            for (int i = 0; i < bandZ.Length; i++)
            {
                Part($"BoilerBand_{i}", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 2.02f, bandZ[i]), new Vector3(2.18f, 0.07f, 2.18f), Quaternion.Euler(90f, 0f, 0f), matBrass, false);
            }

            // Boiler Domes & Brass Safety Whistle
            Part("SteamDome", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 3.12f, 14.6f), new Vector3(0.95f, 0.46f, 0.95f), Quaternion.identity, matIron, false);
            Part("SteamDome_Cap", root.transform, PrimitiveType.Sphere, new Vector3(0f, 3.55f, 14.6f), new Vector3(0.94f, 0.45f, 0.94f), Quaternion.identity, matBrass, false);
            Part("SandDome", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 3.05f, 16.9f), new Vector3(0.82f, 0.38f, 0.82f), Quaternion.identity, matDarkSteel, false);
            Part("SandDome_Cap", root.transform, PrimitiveType.Sphere, new Vector3(0f, 3.40f, 16.9f), new Vector3(0.80f, 0.36f, 0.80f), Quaternion.identity, matIron, false);
            Part("Whistle", root.transform, PrimitiveType.Cylinder, new Vector3(0.45f, 3.38f, 13.5f), new Vector3(0.12f, 0.28f, 0.12f), Quaternion.identity, matBrass, false);

            // Tall Flared Smokestack aligned with ChimneySmoke
            Part("Smokestack_Base", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 3.25f, 19.8f), new Vector3(0.58f, 0.48f, 0.58f), Quaternion.identity, matDarkSteel, false);
            Part("Smokestack_Flare", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 3.92f, 19.8f), new Vector3(0.76f, 0.24f, 0.76f), Quaternion.identity, matDarkSteel, false);
            Part("Smokestack_Crown", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 4.18f, 19.8f), new Vector3(0.84f, 0.08f, 0.84f), Quaternion.identity, matBrass, false);

            Transform smoke = loco.Find("ChimneySmoke");
            if (smoke != null) smoke.localPosition = new Vector3(0f, 4.35f, 19.8f);

            // Front Twin-Beam Headlight + Marker Lamps
            Part("Headlight_Mount", root.transform, PrimitiveType.Cube, new Vector3(0f, 3.12f, 20.75f), new Vector3(0.62f, 0.18f, 0.56f), Quaternion.identity, matDarkSteel, false);
            Part("Headlight_Body", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 3.42f, 20.82f), new Vector3(0.54f, 0.38f, 0.54f), Quaternion.Euler(90f, 0f, 0f), matDarkSteel, false);
            Part("Headlight_Rim", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 3.42f, 21.22f), new Vector3(0.60f, 0.05f, 0.60f), Quaternion.Euler(90f, 0f, 0f), matBrass, false);
            Part("Headlight_Lens", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 3.42f, 21.25f), new Vector3(0.46f, 0.03f, 0.46f), Quaternion.Euler(90f, 0f, 0f), matWarmLamp, false);

            for (int side = -1; side <= 1; side += 2)
            {
                Part($"MarkerLamp_{side}", root.transform, PrimitiveType.Cylinder, new Vector3(side * 1.12f, 1.38f, 21.05f), new Vector3(0.24f, 0.22f, 0.24f), Quaternion.Euler(90f, 0f, 0f), matBrass, false);
                Part($"MarkerLens_{side}", root.transform, PrimitiveType.Sphere, new Vector3(side * 1.12f, 1.38f, 21.28f), new Vector3(0.20f, 0.20f, 0.10f), Quaternion.identity, matWarmLamp, false);
            }

            // Cab Roof Visor & Exterior Armor Trim around existing Cabin
            Part("Cab_RoofOverhang", root.transform, PrimitiveType.Cube, new Vector3(0f, 3.68f, 9.75f), new Vector3(4.05f, 0.12f, 5.20f), Quaternion.identity, matRoof, false);
            Part("Cab_RoofRibF", root.transform, PrimitiveType.Cube, new Vector3(0f, 3.77f, 12.15f), new Vector3(3.98f, 0.10f, 0.22f), Quaternion.identity, matBrass, false);
            Part("Cab_RoofRibB", root.transform, PrimitiveType.Cube, new Vector3(0f, 3.77f, 7.35f), new Vector3(3.98f, 0.10f, 0.22f), Quaternion.identity, matBrass, false);
            Part("Cab_RoofVent", root.transform, PrimitiveType.Cube, new Vector3(0f, 3.84f, 9.8f), new Vector3(1.1f, 0.18f, 1.3f), Quaternion.identity, matDarkSteel, false);
        }

        // =====================================================================
        // 2. WORKSHOP CAR (TOA TÀU)
        // =====================================================================

        private static void RebuildWorkshopCar(Transform workshop)
        {
            ClearOldChild(workshop, "Workshop_VisualModel");
            GameObject root = new GameObject("Workshop_VisualModel");
            root.transform.SetParent(workshop, false);

            // Exterior Steel I-Beam Sills & Riveted Corner Trim
            for (int side = -1; side <= 1; side += 2)
            {
                Part($"Underframe_Sill_{side}", root.transform, PrimitiveType.Cube, new Vector3(side * 1.88f, 0.62f, 0.5f), new Vector3(0.18f, 0.34f, 10.2f), Quaternion.identity, matDarkSteel, false);
                Part($"Roof_EaveTrim_{side}", root.transform, PrimitiveType.Cube, new Vector3(side * 1.94f, 3.55f, 0.5f), new Vector3(0.14f, 0.16f, 10.35f), Quaternion.identity, matBrass, false);

                // Exterior vertical armor ribs
                float[] ribZs = { -4.45f, -2.6f, -0.8f, 1.4f, 3.3f, 5.35f };
                for (int r = 0; r < ribZs.Length; r++)
                {
                    Part($"SideRib_{side}_{r}", root.transform, PrimitiveType.Cube, new Vector3(side * 1.92f, 2.08f, ribZs[r]), new Vector3(0.08f, 2.85f, 0.16f), Quaternion.identity, matDarkSteel, false);
                }
            }

            // Bogie Frames around front & rear wheel sets (z = -2.4 and z = 3.6)
            BuildBogieFrame(root.transform, "Workshop_Bogie_Rear", -2.4f);
            BuildBogieFrame(root.transform, "Workshop_Bogie_Front", 3.6f);

            // Arched Steel Roof Spine & Ventilators + Stove Chimney
            Part("Roof_Crown", root.transform, PrimitiveType.Cube, new Vector3(0f, 3.74f, 0.5f), new Vector3(3.15f, 0.18f, 10.1f), Quaternion.identity, matRoof, false);
            for (int i = -1; i <= 1; i++)
            {
                Part($"Roof_Rib_{i}", root.transform, PrimitiveType.Cube, new Vector3(0f, 3.84f, 0.5f + i * 3.2f), new Vector3(3.35f, 0.08f, 0.24f), Quaternion.identity, matDarkSteel, false);
            }
            Part("Stove_Chimney", root.transform, PrimitiveType.Cylinder, new Vector3(-1.28f, 4.10f, -2.5f), new Vector3(0.24f, 0.55f, 0.24f), Quaternion.identity, matDarkSteel, false);
            Part("Stove_ChimneyCap", root.transform, PrimitiveType.Cylinder, new Vector3(-1.28f, 4.65f, -2.5f), new Vector3(0.38f, 0.06f, 0.38f), Quaternion.identity, matBrass, false);

            // Sliding Door Overhead Track above SideBoardingRamp (right side, z = 0.5)
            Part("DoorTrack_Rail", root.transform, PrimitiveType.Cube, new Vector3(1.94f, 3.32f, 0.5f), new Vector3(0.10f, 0.12f, 3.1f), Quaternion.identity, matBrass, false);

            // Accordion Gangway Bellows at front (z = 6.0) and rear (z = -5.0)
            BuildGangwayBellows(root.transform, "Gangway_FrontBellows", 6.0f);
            BuildGangwayBellows(root.transform, "Gangway_RearBellows", -5.0f);
        }

        // =====================================================================
        // 3. CARGO CAR / CABOOSE TAIL CAR (ĐUÔI TÀU)
        // =====================================================================

        private static void RebuildCargoCaboose(Transform cargo, Transform trainRoot)
        {
            ClearOldChild(cargo, "CargoCar_VisualModel");
            GameObject root = new GameObject("CargoCar_VisualModel");
            root.transform.SetParent(cargo, false);

            // Exterior sills & corner ribs
            for (int side = -1; side <= 1; side += 2)
            {
                Part($"Caboose_Sill_{side}", root.transform, PrimitiveType.Cube, new Vector3(side * 1.88f, 0.62f, -11.5f), new Vector3(0.18f, 0.34f, 11.2f), Quaternion.identity, matDarkSteel, false);
                Part($"Caboose_Eave_{side}", root.transform, PrimitiveType.Cube, new Vector3(side * 1.94f, 3.55f, -11.5f), new Vector3(0.14f, 0.16f, 11.4f), Quaternion.identity, matBrass, false);

                float[] ribZs = { -16.8f, -14.2f, -11.5f, -8.8f, -6.2f };
                for (int r = 0; r < ribZs.Length; r++)
                {
                    Part($"Caboose_Rib_{side}_{r}", root.transform, PrimitiveType.Cube, new Vector3(side * 1.92f, 2.08f, ribZs[r]), new Vector3(0.08f, 2.85f, 0.16f), Quaternion.identity, matDarkSteel, false);
                }

                // Rear Side Observation Lanterns (Glowing Red Tail Markers)
                Part($"TailLantern_Housing_{side}", root.transform, PrimitiveType.Cube, new Vector3(side * 1.72f, 3.15f, -17.12f), new Vector3(0.24f, 0.32f, 0.24f), Quaternion.identity, matBrass, false);
                Part($"TailLantern_Lens_{side}", root.transform, PrimitiveType.Sphere, new Vector3(side * 1.72f, 3.15f, -17.26f), new Vector3(0.18f, 0.20f, 0.10f), Quaternion.identity, matRedTailGlow, false);
            }

            // Raised Observation Cupola on Roof (Signature Caboose / Đuôi tàu silhouette!)
            Part("Cupola_Base", root.transform, PrimitiveType.Cube, new Vector3(0f, 4.08f, -11.5f), new Vector3(2.45f, 0.85f, 3.20f), Quaternion.identity, matWood, true);
            Part("Cupola_GlassF", root.transform, PrimitiveType.Cube, new Vector3(0f, 4.12f, -9.88f), new Vector3(1.65f, 0.45f, 0.06f), Quaternion.identity, matGlass, false);
            Part("Cupola_GlassB", root.transform, PrimitiveType.Cube, new Vector3(0f, 4.12f, -13.12f), new Vector3(1.65f, 0.45f, 0.06f), Quaternion.identity, matGlass, false);
            Part("Cupola_Roof", root.transform, PrimitiveType.Cube, new Vector3(0f, 4.58f, -11.5f), new Vector3(2.85f, 0.16f, 3.60f), Quaternion.identity, matRoof, true);
            Part("Cupola_RoofTrim", root.transform, PrimitiveType.Cube, new Vector3(0f, 4.68f, -11.5f), new Vector3(2.60f, 0.08f, 3.35f), Quaternion.identity, matBrass, false);

            // Rear Veranda Platform & Iron Safety Railings
            Part("Tail_VerandaDeck", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.72f, -17.65f), new Vector3(3.45f, 0.22f, 1.45f), Quaternion.identity, matFloor, true, LayerMask.NameToLayer("TrainFloor"));
            Part("Tail_BufferBeam", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.62f, -18.55f), new Vector3(3.35f, 0.38f, 0.36f), Quaternion.identity, matDarkSteel, true);
            Part("Tail_Coupler", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.62f, -18.95f), new Vector3(0.32f, 0.26f, 0.65f), Quaternion.identity, matDarkSteel, false);

            // Rear Railings (leaving center open for Cargo_RearRamp)
            Part("Tail_RailL", root.transform, PrimitiveType.Cube, new Vector3(-1.58f, 1.32f, -17.65f), new Vector3(0.08f, 0.95f, 1.40f), Quaternion.identity, matDarkSteel, true);
            Part("Tail_RailR", root.transform, PrimitiveType.Cube, new Vector3(1.58f, 1.32f, -17.65f), new Vector3(0.08f, 0.95f, 1.40f), Quaternion.identity, matDarkSteel, true);
            Part("Tail_RailBackL", root.transform, PrimitiveType.Cube, new Vector3(-1.15f, 1.32f, -18.30f), new Vector3(0.92f, 0.95f, 0.08f), Quaternion.identity, matDarkSteel, true);
            Part("Tail_RailBackR", root.transform, PrimitiveType.Cube, new Vector3(1.15f, 1.32f, -18.30f), new Vector3(0.92f, 0.95f, 0.08f), Quaternion.identity, matDarkSteel, true);

            // Brake wheel on rear veranda
            Part("Tail_BrakeShaft", root.transform, PrimitiveType.Cylinder, new Vector3(1.15f, 1.45f, -18.22f), new Vector3(0.06f, 0.65f, 0.06f), Quaternion.identity, matDarkSteel, false);
            Part("Tail_BrakeWheel", root.transform, PrimitiveType.Cylinder, new Vector3(1.15f, 2.08f, -18.22f), new Vector3(0.46f, 0.05f, 0.46f), Quaternion.identity, matBrass, false);

            // Rear Bogies & Wheels
            BuildBogieFrame(root.transform, "Cargo_Bogie_Front", -8.2f);
            BuildBogieFrame(root.transform, "Cargo_Bogie_Rear", -14.8f);
            BuildWheelPair(root.transform, "Cargo_Wheels_F1", -7.5f);
            BuildWheelPair(root.transform, "Cargo_Wheels_F2", -8.9f);
            BuildWheelPair(root.transform, "Cargo_Wheels_R1", -14.1f);
            BuildWheelPair(root.transform, "Cargo_Wheels_R2", -15.5f);
        }

        // =====================================================================
        // 4. BOXCAR WAGON PREFAB / SPAWNED WAGON
        // =====================================================================

        public static void RebuildBoxcarWagon(GameObject wagonRoot)
        {
            if (wagonRoot == null) return;
            EnsureMaterials();

            ClearOldChild(wagonRoot.transform, "Model");
            ClearOldChild(wagonRoot.transform, "Boxcar_VisualModel");

            GameObject root = new GameObject("Boxcar_VisualModel");
            root.transform.SetParent(wagonRoot.transform, false);

            int floorLayer = LayerMask.NameToLayer("TrainFloor");

            // Underframe chassis + planked walkable interior floor (aligned with Collider_Floor at y=1.13, z=0.15)
            Part("Boxcar_Chassis", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.85f, 0.15f), new Vector3(3.52f, 0.34f, 13.1f), Quaternion.identity, matDarkSteel, false);
            Part("Boxcar_Floor", root.transform, PrimitiveType.Cube, new Vector3(0f, 1.13f, 0.15f), new Vector3(3.48f, 0.24f, 13.06f), Quaternion.identity, matFloor, false, floorLayer);

            // End walls (Front z=5.56, Rear z=-6.28)
            Part("Boxcar_FrontWall", root.transform, PrimitiveType.Cube, new Vector3(0f, 2.30f, 5.56f), new Vector3(3.48f, 2.20f, 0.20f), Quaternion.identity, matWood, false);
            Part("Boxcar_FrontHeader", root.transform, PrimitiveType.Cube, new Vector3(0f, 3.42f, 5.56f), new Vector3(3.56f, 0.16f, 0.26f), Quaternion.identity, matIron, false);
            Part("Boxcar_RearWall", root.transform, PrimitiveType.Cube, new Vector3(0f, 2.30f, -6.28f), new Vector3(3.48f, 2.20f, 0.20f), Quaternion.identity, matWood, false);
            Part("Boxcar_RearHeader", root.transform, PrimitiveType.Cube, new Vector3(0f, 3.42f, -6.28f), new Vector3(3.56f, 0.16f, 0.26f), Quaternion.identity, matIron, false);

            // Left & Right Walls split around the center sliding doorway (matches Collider_Left/RightWall_Front & Rear)
            for (int side = -1; side <= 1; side += 2)
            {
                float wx = side * 1.65f;
                // Rear wall section (z = -4.12, length 4.5)
                Part($"Wall_Rear_{side}", root.transform, PrimitiveType.Cube, new Vector3(wx, 2.28f, -4.12f), new Vector3(0.18f, 2.15f, 4.50f), Quaternion.identity, matWood, false);
                // Front wall section (z = +3.90, length 5.58)
                Part($"Wall_Front_{side}", root.transform, PrimitiveType.Cube, new Vector3(wx, 2.28f, 3.90f), new Vector3(0.18f, 2.15f, 5.58f), Quaternion.identity, matWood, false);
                // Header beam spanning doorway
                Part($"Wall_TopBeam_{side}", root.transform, PrimitiveType.Cube, new Vector3(wx, 3.32f, 0.0f), new Vector3(0.22f, 0.34f, 13.1f), Quaternion.identity, matIron, false);
                // Steel vertical ribs
                float[] ribZ = { -6.1f, -4.0f, -1.9f, 1.15f, 3.4f, 5.45f };
                for (int r = 0; r < ribZ.Length; r++)
                {
                    Part($"Rib_{side}_{r}", root.transform, PrimitiveType.Cube, new Vector3(side * 1.76f, 2.25f, ribZ[r]), new Vector3(0.08f, 2.35f, 0.15f), Quaternion.identity, matDarkSteel, false);
                }
            }

            // Corrugated Roof + Vents + Warm Ceiling Lamp Housing
            Part("Boxcar_RoofMain", root.transform, PrimitiveType.Cube, new Vector3(0f, 3.62f, 0.04f), new Vector3(3.74f, 0.24f, 13.2f), Quaternion.identity, matRoof, false);
            Part("Boxcar_RoofCrown", root.transform, PrimitiveType.Cube, new Vector3(0f, 3.80f, 0.04f), new Vector3(2.90f, 0.14f, 13.0f), Quaternion.identity, matDarkSteel, false);
            Part("Boxcar_LampMesh", root.transform, PrimitiveType.Sphere, new Vector3(0f, 3.35f, -0.40f), new Vector3(0.30f, 0.16f, 0.30f), Quaternion.identity, matWarmLamp, false);

            // End platforms + Coupler blocks + Bogies & Wheels
            Part("FrontPlatform", root.transform, PrimitiveType.Cube, new Vector3(0f, 1.05f, 6.22f), new Vector3(2.4f, 0.14f, 1.1f), Quaternion.identity, matFloor, false, floorLayer);
            Part("RearPlatform", root.transform, PrimitiveType.Cube, new Vector3(0f, 1.05f, -6.52f), new Vector3(2.4f, 0.14f, 0.8f), Quaternion.identity, matFloor, false, floorLayer);
            Part("FrontCouplerBar", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.92f, 6.65f), new Vector3(0.32f, 0.24f, 0.60f), Quaternion.identity, matDarkSteel, false);
            Part("RearCouplerBar", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.92f, -6.70f), new Vector3(0.32f, 0.24f, 0.60f), Quaternion.identity, matDarkSteel, false);

            BuildBogieFrame(root.transform, "Boxcar_Bogie_Front", 3.6f, 0.56f);
            BuildBogieFrame(root.transform, "Boxcar_Bogie_Rear", -3.8f, 0.56f);
            BuildWheelPair(root.transform, "Boxcar_Wheels_F1", 4.3f);
            BuildWheelPair(root.transform, "Boxcar_Wheels_F2", 2.9f);
            BuildWheelPair(root.transform, "Boxcar_Wheels_R1", -3.1f);
            BuildWheelPair(root.transform, "Boxcar_Wheels_R2", -4.5f);
        }

        // =====================================================================
        // SHARED STRUCTURAL HELPERS
        // =====================================================================

        private static void BuildBogieFrame(Transform parent, string name, float centerZ, float y = 0.52f)
        {
            GameObject bogie = new GameObject(name);
            bogie.transform.SetParent(parent, false);
            bogie.transform.localPosition = new Vector3(0f, y, centerZ);

            Part("SideBeam_L", bogie.transform, PrimitiveType.Cube, new Vector3(-1.26f, 0f, 0f), new Vector3(0.16f, 0.30f, 2.55f), Quaternion.identity, matDarkSteel, false);
            Part("SideBeam_R", bogie.transform, PrimitiveType.Cube, new Vector3(1.26f, 0f, 0f), new Vector3(0.16f, 0.30f, 2.55f), Quaternion.identity, matDarkSteel, false);
            Part("Bolster", bogie.transform, PrimitiveType.Cube, new Vector3(0f, 0.08f, 0f), new Vector3(2.65f, 0.20f, 0.45f), Quaternion.identity, matIron, false);
            Part("Spring_L", bogie.transform, PrimitiveType.Cylinder, new Vector3(-1.28f, 0.05f, 0f), new Vector3(0.24f, 0.20f, 0.24f), Quaternion.identity, matBrass, false);
            Part("Spring_R", bogie.transform, PrimitiveType.Cylinder, new Vector3(1.28f, 0.05f, 0f), new Vector3(0.24f, 0.20f, 0.24f), Quaternion.identity, matBrass, false);
        }

        private static void BuildWheelPair(Transform parent, string name, float zPos)
        {
            GameObject pair = new GameObject(name);
            pair.transform.SetParent(parent, false);
            pair.transform.localPosition = new Vector3(0f, 0.52f, zPos);

            Part("Axle", pair.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.16f, 1.25f, 0.16f), Quaternion.Euler(0f, 0f, 90f), matDarkSteel, false);
            Part("Wheel_L", pair.transform, PrimitiveType.Cylinder, new Vector3(-1.05f, 0f, 0f), new Vector3(0.92f, 0.12f, 0.92f), Quaternion.Euler(0f, 0f, 90f), matIron, false);
            Part("Wheel_R", pair.transform, PrimitiveType.Cylinder, new Vector3(1.05f, 0f, 0f), new Vector3(0.92f, 0.12f, 0.92f), Quaternion.Euler(0f, 0f, 90f), matIron, false);
            Part("Hub_L", pair.transform, PrimitiveType.Cylinder, new Vector3(-1.14f, 0f, 0f), new Vector3(0.32f, 0.06f, 0.32f), Quaternion.Euler(0f, 0f, 90f), matBrass, false);
            Part("Hub_R", pair.transform, PrimitiveType.Cylinder, new Vector3(1.14f, 0f, 0f), new Vector3(0.32f, 0.06f, 0.32f), Quaternion.Euler(0f, 0f, 90f), matBrass, false);
        }

        private static void BuildGangwayBellows(Transform parent, string name, float centerZ)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(0f, 2.2f, centerZ);

            Part("TopHood", g.transform, PrimitiveType.Cube, new Vector3(0f, 1.25f, 0f), new Vector3(1.95f, 0.16f, 1.75f), Quaternion.identity, matDarkSteel, false);
            Part("SideHood_L", g.transform, PrimitiveType.Cube, new Vector3(-0.92f, 0f, 0f), new Vector3(0.12f, 2.45f, 1.75f), Quaternion.identity, matDarkSteel, false);
            Part("SideHood_R", g.transform, PrimitiveType.Cube, new Vector3(0.92f, 0f, 0f), new Vector3(0.12f, 2.45f, 1.75f), Quaternion.identity, matDarkSteel, false);
        }

        private static void DisableLegacyVisual(Transform parent, string childName)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                r.enabled = false;
        }

        private static GameObject Part(
            string name, Transform parent, PrimitiveType type,
            Vector3 pos, Vector3 scale, Quaternion rot, Material mat,
            bool keepCollider, int layer = -1)
        {
            return ProceduralMeshFactory.CreatePart(name, parent, type, pos, scale, rot, mat, keepCollider, layer);
        }
    }
}
