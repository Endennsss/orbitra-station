using System.Numerics;

namespace Content.Client._Orbitra.Expeditions;

/// <summary>Проекция орбитального манёвра. Курс и тяга следуют кривой полёта, а место посадки закреплено на сфере.</summary>
internal readonly record struct OrbitraExpeditionFlight(Vector2 Planet, float Radius, Vector2 Ship, float Size,
    float Depth, float Heading, Vector2 LocalAcceleration, float ShipOpacity)
{
    private static readonly Vector2 Orbit = new(-0.27f, 0.21f);
    private static readonly Vector2 Turn = new(-0.01f, 0.26f);
    private static readonly Vector2 Surface = new(0.15f, 0.65f);

    private static Vector2 FlightScale(Vector2 viewport) => new(MathF.Min(viewport.X, viewport.Y * 1.65f), viewport.Y);

    internal float NozzlePower(Vector2 exhaustDirection)
    {
        var demand = Math.Clamp(-Vector2.Dot(LocalAcceleration, exhaustDirection) / 3.8f, 0f, 1f);
        // Малая поперечная коррекция даётся импульсами; при полной тяге двигатель горит непрерывно.
        var pulse = 0.5f + 0.5f * MathF.Cos(Depth * MathF.Tau * 6f);
        return demand * Math.Clamp(demand + pulse, 0f, 1f);
    }

    internal static Vector2 PositionAt(Vector2 viewport, float depth)
    {
        var position = Vector2.Lerp(Vector2.Lerp(Orbit, Turn, depth), Vector2.Lerp(Turn, Surface, depth), depth);
        return new Vector2(viewport.X * 0.5f, 0f) + position * FlightScale(viewport);
    }

    internal static OrbitraExpeditionFlight Project(Vector2 viewport, float progress, bool landing)
    {
        var t = Math.Clamp(progress, 0f, 1f);
        var direction = landing ? 1f : -1f;
        var depth = t * t * (3f - 2f * t);
        if (!landing)
            depth = 1f - depth;

        var scale = FlightScale(viewport) / viewport.Y;
        var tangent = 2f * Vector2.Lerp(Turn - Orbit, Surface - Turn, depth) * scale;
        var forward = Vector2.Normalize(tangent) * direction;
        var heading = MathF.Atan2(forward.Y, forward.X);
        // Вторая производная включает торможение вдоль дуги и тягу для изменения курса.
        var speed = 6f * t * (1f - t);
        var acceleration = 2f * (Surface - 2f * Turn + Orbit) * scale * (speed * speed) +
                           tangent * (6f * (1f - 2f * t) * direction);
        var local = new Vector2(Vector2.Dot(acceleration, forward),
            Vector2.Dot(acceleration, new Vector2(-forward.Y, forward.X)));
        // В начале и в конце манёвра сопла плавно выходят на режим и гаснут.
        local *= Math.Clamp(MathF.Min(t, 1f - t) * 22f, 0f, 1f);
        // Камера приближается к площадке только во время орбитального манёвра.
        var radius = OrbitraPlanetOverlay.DiscRadius(viewport) * (1f + 2.4f * depth * depth);
        var planet = PositionAt(viewport, 1f) - new Vector2(0.18f, 0.35f) * radius;
        var orbitSize = MathF.Min(viewport.X, viewport.Y) * 0.27f;
        var surfaceSize = MathF.Min(4f, orbitSize);
        var remaining = 1f - depth;
        var size = surfaceSize + (orbitSize - surfaceSize) * remaining * remaining;
        // Только последние несколько экранных пикселей корпуса плавно исчезают у площадки.
        var visibility = Math.Clamp((size - 4f) / 6f, 0f, 1f);
        var opacity = visibility * visibility * (3f - 2f * visibility);
        return new(planet, radius, PositionAt(viewport, depth), size, depth, heading, local, opacity);
    }
}
