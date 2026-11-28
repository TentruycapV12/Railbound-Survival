using System;
using UnityEngine;

namespace TrainSimulator.Core
{
    public static class EventBus
    {
        public static event Action<int, float, bool> OnTimeUpdated;
        public static event Action<bool> OnDayPhaseChanged;
        public static event Action<float, float, float, float> OnTrainStatsChanged;
        public static event Action<float, float, float, float> OnPlayerStatsChanged;
        public static event Action OnInventoryChanged;
        public static event Action<int> OnHotbarChanged;
        public static event Action<StationType> OnStationOpened;
        public static event Action OnStationClosed;
        public static event Action<string> OnNotification;
        public static event Action<string> OnGameOver;
        public static event Action<float, float, string, bool> OnRouteUpdated; // progress01, distM, nextStopInfo, inSafeZone
        public static event Action<int> OnEnemyKilled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEvents()
        {
            OnTimeUpdated = null;
            OnDayPhaseChanged = null;
            OnTrainStatsChanged = null;
            OnPlayerStatsChanged = null;
            OnInventoryChanged = null;
            OnHotbarChanged = null;
            OnStationOpened = null;
            OnStationClosed = null;
            OnNotification = null;
            OnGameOver = null;
            OnRouteUpdated = null;
            OnEnemyKilled = null;
        }

        public static void RaiseTimeUpdated(int day, float hour24, bool isNight) => OnTimeUpdated?.Invoke(day, hour24, isNight);
        public static void RaiseDayPhaseChanged(bool isNight) => OnDayPhaseChanged?.Invoke(isNight);
        public static void RaiseTrainStatsChanged(float fuel, float pressure, float durability, float speed) => OnTrainStatsChanged?.Invoke(fuel, pressure, durability, speed);
        public static void RaisePlayerStatsChanged(float hp, float stamina, float hunger, float sanity) => OnPlayerStatsChanged?.Invoke(hp, stamina, hunger, sanity);
        public static void RaiseInventoryChanged() => OnInventoryChanged?.Invoke();
        public static void RaiseHotbarChanged(int activeSlot) => OnHotbarChanged?.Invoke(activeSlot);
        public static void RaiseStationOpened(StationType station) => OnStationOpened?.Invoke(station);
        public static void RaiseStationClosed() => OnStationClosed?.Invoke();
        public static void RaiseNotification(string msg) => OnNotification?.Invoke(msg);
        public static void RaiseGameOver(string reason) => OnGameOver?.Invoke(reason);
        public static void RaiseRouteUpdated(float progress01, float distM, string nextStopInfo, bool inSafeZone) => OnRouteUpdated?.Invoke(progress01, distM, nextStopInfo, inSafeZone);
        public static void RaiseEnemyKilled(int totalKills) => OnEnemyKilled?.Invoke(totalKills);
    }
}
