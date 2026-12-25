using PutMastera.Core;

namespace PutMastera.Fighters
{
    /// <summary>
    /// Прыжок задаётся высотой и временем в воздухе — так его удобно настраивать дизайнеру.
    /// Отсюда: g = 8h / T², v0 = 4h / T.
    /// </summary>
    public static class JumpPhysics
    {
        public static float Gravity(float height, int airFrames)
        {
            var t = AirSeconds(airFrames);
            return 8f * height / (t * t);
        }

        public static float LaunchVelocity(float height, int airFrames)
        {
            return 4f * height / AirSeconds(airFrames);
        }

        private static float AirSeconds(int airFrames) => airFrames / (float)FightSimulation.FramesPerSecond;
    }
}
