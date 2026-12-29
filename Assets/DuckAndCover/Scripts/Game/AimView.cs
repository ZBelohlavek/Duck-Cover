namespace DuckAndCover.Game
{
    /// <summary>
    /// How far the local player's sight is up: 0 from the hip, 1 looking through it. LocalPlayer sets it every
    /// frame and the HUD reads it to swap the reticle. It stays 0 for heroes whose weapon has no aim view.
    /// </summary>
    public static class AimView
    {
        public static float Fraction;
    }
}
