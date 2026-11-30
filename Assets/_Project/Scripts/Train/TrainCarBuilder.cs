using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Player;

namespace TrainSimulator.Train
{
    /// <summary>
    /// Interactive coupler station at the rear of the last train car.
    /// Consumes 15 Wood + 5 Iron Ore when interacted with ([E]) to spawn and couple a Boxcar Wagon.
    /// </summary>
    [DefaultExecutionOrder(-45)]
    public class TrainCarBuilder : MonoBehaviour, IInteractable
    {
        [Header("Build Configuration")]
        [SerializeField] private GameObject boxcarPrefab;
        [SerializeField] private int woodCost = 15;
        [SerializeField] private int oreCost = 5;
        [SerializeField] private float couplerGap = 0.08f;

        [Header("Train & Coupler References")]
        [SerializeField] private TrainController trainController;
        [SerializeField] private Transform currentTailCoupler;
        [SerializeField] private Vector3 stationOffsetFromCoupler = new Vector3(-2.30f, -0.22f, 0.10f);

        private readonly List<CoupledWagonEntry> coupledWagons = new List<CoupledWagonEntry>();

        public int CoupledWagonCount => coupledWagons.Count;
        public Transform CurrentTailCoupler => currentTailCoupler;
        public int WoodCost => woodCost;
        public int OreCost => oreCost;

        private struct CoupledWagonEntry
        {
            public Transform wagonTransform;
            public Transform frontCoupler;
            public Transform rearCoupler;
            public Transform leadCoupler;
        }

        public void Initialize(TrainController controller, Transform initialTailCoupler, GameObject prefab)
        {
            trainController = controller;
            currentTailCoupler = initialTailCoupler;
            if (prefab != null) boxcarPrefab = prefab;
        }

        private void Awake()
        {
            if (trainController == null) trainController = GetComponentInParent<TrainController>();
            if (trainController == null) trainController = FindAnyObjectByType<TrainController>();
        }

        private void LateUpdate()
        {
            // Keep coupled wagons explicitly aligned behind their lead coupler along the track
            if (coupledWagons.Count == 0) return;

            for (int i = 0; i < coupledWagons.Count; i++)
            {
                CoupledWagonEntry entry = coupledWagons[i];
                if (entry.wagonTransform == null || entry.leadCoupler == null || entry.frontCoupler == null) continue;

                Vector3 frontLocalOffset = entry.wagonTransform.InverseTransformPoint(entry.frontCoupler.position);
                Vector3 desiredPos = entry.leadCoupler.position - entry.wagonTransform.TransformVector(frontLocalOffset) - new Vector3(0f, 0f, couplerGap);
                desiredPos.x = entry.leadCoupler.position.x;
                desiredPos.y = trainController != null ? trainController.transform.position.y : 0f;
                entry.wagonTransform.position = desiredPos;
            }
        }

        public string GetInteractPrompt()
        {
            if (NetSession.IsOnline && NetSession.Ready)
            {
                SharedTrainNetworkManager shared = NetSession.Shared;
                return $"[E] Build Boxcar Wagon (Crew stockpile {shared.SharedWood.Value}/{shared.BoxcarWoodCost} Wood, " +
                       $"{shared.SharedOre.Value}/{shared.BoxcarOreCost} Ore — adds what you carry)";
            }
            return $"[E] Build Boxcar Wagon ({woodCost} Wood + {oreCost} Ore)";
        }

        public void Interact(GameObject interactor)
        {
            Inventory inv = interactor != null ? interactor.GetComponent<Inventory>() : null;
            if (inv == null) inv = NetSession.LocalInventory;
            if (inv == null) inv = FindAnyObjectByType<Inventory>();
            if (inv == null) return;

            TryBuildBoxcar(inv, interactor);
        }

        /// <summary>
        /// Co-op: the player pays what is still missing from the crew stockpile out of their own bag,
        /// then the host builds the wagon for everyone once the stockpile covers the cost.
        /// </summary>
        private bool ContributeAndRequestBuild(Inventory inv)
        {
            SharedTrainNetworkManager shared = NetSession.Shared;
            int giveWood = SharedStockpileMath.ComputeContribution(inv.GetCount(ResourceType.Wood), shared.SharedWood.Value, shared.BoxcarWoodCost);
            int giveOre = SharedStockpileMath.ComputeContribution(inv.GetCount(ResourceType.IronOre), shared.SharedOre.Value, shared.BoxcarOreCost);

            if (giveWood > 0) inv.TryConsumeResource(ResourceType.Wood, giveWood);
            if (giveOre > 0) inv.TryConsumeResource(ResourceType.IronOre, giveOre);

            shared.RequestContributeAndBuildBoxcarServerRpc(giveWood, giveOre);
            return true;
        }

        public bool TryBuildBoxcar(Inventory inv, GameObject interactor = null)
        {
            if (inv == null) return false;
            if (boxcarPrefab == null)
            {
                EventBus.RaiseNotification("Boxcar prefab is not assigned!");
                return false;
            }

            if (NetSession.IsOnline && NetSession.Ready)
            {
                return ContributeAndRequestBuild(inv);
            }

            int haveWood = inv.GetCount(ResourceType.Wood);
            int haveOre = inv.GetCount(ResourceType.IronOre);
            if (haveWood < woodCost || haveOre < oreCost)
            {
                EventBus.RaiseNotification($"Need {woodCost} Wood + {oreCost} Iron Ore to build Boxcar Wagon! (Have {haveWood}W, {haveOre}O)");
                return false;
            }

            var cost = new List<ResourceAmount>(2)
            {
                new ResourceAmount { type = ResourceType.Wood, amount = woodCost },
                new ResourceAmount { type = ResourceType.IronOre, amount = oreCost }
            };

            if (!inv.ConsumeIngredients(cost)) return false;

            GameObject built = BuildBoxcarLocal(interactor);
            if (built == null) return false;

            EventBus.RaiseNotification($"Built & coupled {built.name}! (-{woodCost} Wood, -{oreCost} Ore)");
            return true;
        }

        /// <summary>
        /// Co-op: build wagons until this machine has as many as the host says exist.
        /// </summary>
        public void SyncWagonCount(int targetCount)
        {
            int guard = 0;
            while (coupledWagons.Count < targetCount && guard++ < 32)
            {
                if (BuildBoxcarLocal(null) == null) break;
            }
        }

        /// <summary>
        /// Spawns one wagon behind the current tail and couples it. No cost is charged here.
        /// Every machine runs this itself, so the wagon is a plain child of its local train.
        /// </summary>
        public GameObject BuildBoxcarLocal(GameObject interactor = null)
        {
            if (boxcarPrefab == null) return null;

            Transform leadCoupler = currentTailCoupler;
            if (leadCoupler == null && trainController != null)
            {
                leadCoupler = trainController.transform;
            }

            Quaternion spawnRot = trainController != null ? trainController.transform.rotation : Quaternion.identity;
            Transform parentTr = trainController != null ? trainController.transform : null;

            GameObject wagon = Instantiate(boxcarPrefab, Vector3.zero, spawnRot);
            wagon.name = $"BoxcarWagon_{coupledWagons.Count + 1:00}";
            TrainVisualRebuilder.UpgradeBoxcarIfNeeded(wagon);

            // The prefab carries a NetworkObject, but wagons are built locally on each machine and
            // never network-spawned. An unspawned NetworkObject refuses to be re-parented, so it is
            // removed before the wagon is attached to the train.
            NetworkObject wagonNetObj = wagon.GetComponent<NetworkObject>();
            if (wagonNetObj != null) DestroyImmediate(wagonNetObj);
            if (parentTr != null) wagon.transform.SetParent(parentTr, true);

            Transform frontCoupler = wagon.transform.Find("FrontCoupler");
            Transform rearCoupler = wagon.transform.Find("RearCoupler");

            Vector3 frontLocal = frontCoupler != null ? frontCoupler.localPosition : new Vector3(0f, 1.0f, 6.76f);
            Vector3 leadPos = leadCoupler != null ? leadCoupler.position : new Vector3(0f, 1.0f, -19.25f);
            Vector3 spawnPos = new Vector3(
                trainController != null ? trainController.transform.position.x : 0f,
                trainController != null ? trainController.transform.position.y : 0f,
                leadPos.z - frontLocal.z - couplerGap
            );
            wagon.transform.position = spawnPos;
            Physics.SyncTransforms();

            coupledWagons.Add(new CoupledWagonEntry
            {
                wagonTransform = wagon.transform,
                frontCoupler = frontCoupler,
                rearCoupler = rearCoupler,
                leadCoupler = leadCoupler
            });

            // Advance the tail anchor and move this build station to the new last wagon's tail
            if (rearCoupler != null)
            {
                currentTailCoupler = rearCoupler;
                transform.position = rearCoupler.position + stationOffsetFromCoupler;
            }

            // Safety check: if player stood directly under the newly spawned boxcar floor, move player clear to the side
            if (interactor != null)
            {
                CharacterController cc = interactor.GetComponent<CharacterController>();
                if (cc != null)
                {
                    Vector3 p = interactor.transform.position;
                    if (Mathf.Abs(p.x - spawnPos.x) < 2.0f && p.y < 1.25f && p.z <= leadPos.z && p.z >= (rearCoupler != null ? rearCoupler.position.z : spawnPos.z - 7.0f))
                    {
                        cc.enabled = false;
                        interactor.transform.position = new Vector3(spawnPos.x - 2.65f, Mathf.Max(0.05f, p.y), p.z);
                        cc.enabled = true;
                    }
                }
            }

            if (SoundManager.Instance != null) SoundManager.Instance.PlayCraftForge();
            return wagon;
        }
    }
}
