namespace ConchTrajectory.Core;

// Distance along the remaining route, in world units. Fixed stops keep a given
// point stable if a distant bounce is added, removed or clipped by the camera.
internal static class PathFade
{
    internal const float DefaultStrength = .80f;
    internal const float Near = 3f, Middle = 18f, Far = 36f;
    private const float MiddleWeight = .625f;

    // Each interval is linear, so the mesh needs at most three extra cuts per route.
    internal static float NextStop(float distance) =>
        distance < Near ? Near : distance < Middle ? Middle : distance < Far ? Far : float.PositiveInfinity;

    internal static float Factor(float distance, float strength)
    {
        if (strength <= 0 || distance <= Near) return 1;
        float amount = distance < Middle ? MiddleWeight * ((distance - Near) / (Middle - Near)) :
            distance < Far ? MiddleWeight + (1 - MiddleWeight) * ((distance - Middle) / (Far - Middle)) : 1;
        return 1 - strength * amount;
    }

    internal static byte Alpha(byte opacity, float distance, float strength) =>
        (byte)(opacity * Factor(distance, strength) + .5f);
}
