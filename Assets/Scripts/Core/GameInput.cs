/// <summary>
/// Simple static gate that blocks gameplay input while any UI panel is open.
/// </summary>
public static class GameInput
{
    public static bool Blocked { get; set; } = false;
}
