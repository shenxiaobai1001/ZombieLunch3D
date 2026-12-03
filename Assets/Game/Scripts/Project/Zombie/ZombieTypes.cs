namespace Game.Zombie
{
    public enum ZombieType : byte
    {
        Normal = 0,
        Allstar = 1,
        Ball = 2,
        Giant = 3,
        Icecar = 4,
        Boss = 5,
    }

    public enum ZombieState : byte
    {
        Idle = 0,
        Move = 1,
        Attack = 2,
        Dead = 3,
        Attack2 = 4,
    }

    /// <summary>受击部位：冰车车身掉血少，车上僵尸掉血多。</summary>
    public enum ZombieHitPart : byte
    {
        Default = 0,
        IcecarBody = 1,
        IcecarDriver = 2,
    }
}
