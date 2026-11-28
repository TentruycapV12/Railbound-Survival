using System;

namespace TrainSimulator.Core
{
    public enum ResourceType
    {
        Wood = 0,
        Coal = 1,
        IronOre = 2,
        IronIngot = 3,
        BlueCrystal = 4,
        ShotgunAmmo = 5,
        Food = 6,
        Medkit = 7
    }

    public enum ToolType
    {
        None = 0,
        Axe = 1,
        Pickaxe = 2,
        RepairHammer = 3,
        IronAxe = 4,
        IronSword = 5,
        Shotgun = 6,
        Flashlight = 7
    }

    public enum ThrottleLevel
    {
        Stop = 0,
        Slow = 1,
        Full = 2
    }

    public enum StationType
    {
        Firebox = 0,
        Furnace = 1,
        Workbench = 2,
        Bookshelf = 3,
        MapTable = 4,
        Trader = 5
    }

    public enum StopType
    {
        ResourceClearing = 0,
        AbandonedVillage = 1,
        SafeOutpost = 2
    }

    public enum BarricadeTier
    {
        None = 0,
        Wood = 1,
        Iron = 2
    }

    [Serializable]
    public struct ResourceAmount
    {
        public ResourceType type;
        public int amount;
    }
}
