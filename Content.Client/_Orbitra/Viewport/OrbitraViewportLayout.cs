namespace Content.Client._Orbitra.Viewport;

internal static class OrbitraViewportLayout
{
    /// <summary>Вписывает видимый участок мира в серверные пределы, сохраняя пропорции игровой области.</summary>
    internal static Vector2i GetWorldSize(Vector2i limit, Vector2i screen)
    {
        if (screen.X <= 0 || screen.Y <= 0 || limit.X <= 0 || limit.Y <= 0)
            return Vector2i.One;

        var scale = Math.Min((double) limit.X / screen.X, (double) limit.Y / screen.Y);
        return new Vector2i(Math.Max(1, (int) Math.Round(screen.X * scale)),
            Math.Max(1, (int) Math.Round(screen.Y * scale)));
    }
}
