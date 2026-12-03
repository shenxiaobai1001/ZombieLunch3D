namespace Game.Plant
{
    public enum PlantType : byte
    {
        PeaShooter = 0,
        IcePeaShooter = 1,
        Cherry = 2,
        Papper = 3,
        Nut = 4,
        SunFlower = 5,
    }

    /// <summary>坐地 / 站立。</summary>
    public enum PlantPose : byte
    {
        Sit = 0,
        Stand = 1,
    }

    public enum PlantState : byte
    {
        Appear = 0,
        Idle = 1,
        Move = 2,
        Attack = 3,
        Trigger = 4,
        Dead = 5,
    }
}
