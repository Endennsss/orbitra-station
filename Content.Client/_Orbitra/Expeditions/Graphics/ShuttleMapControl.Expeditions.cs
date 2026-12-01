using System.Numerics;
using Content.Shared._Orbitra.Expeditions;
using Robust.Client.Graphics;
using Robust.Shared.Physics.Components;

#pragma warning disable IDE0130
namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleMapControl
{
    private List<OrbitraSurveyContact>? GetChartedPlanets()
    {
        return EntManager.GetComponentOrNull<OrbitraExpeditionSkyComponent>(_mapSystem.GetMapOrInvalid(ViewingMap))?.Planets;
    }

    private void DrawChartedPlanets(DrawingHandleScreen handle, List<OrbitraSurveyContact>? planets)
    {
        if (planets == null)
            return;

        foreach (var planet in planets)
        {
            if (planet.Map != ViewingMap)
                continue;

            var delta = planet.Position - Offset;
            DrawChartedPlanet(handle, ScalePosition(new Vector2(delta.X, -delta.Y)), planet,
                selected: false, drawBearing: false);
        }
    }

    // Собственный транспондер доступен до первого опроса остальных судов.
    private void DrawOrbitalShipFix(DrawingHandleScreen handle)
    {
        if (!EntManager.TryGetComponent(_shuttleEntity, out TransformComponent? xform) || xform.MapID != ViewingMap ||
            !EntManager.TryGetComponent(_shuttleEntity, out PhysicsComponent? body))
            return;

        var (origin, rotation) = _xformSystem.GetWorldPositionRotation(xform);
        var delta = Maps.GetGridPosition((_shuttleEntity.Value, body), origin, rotation) - Offset;
        var center = ScalePosition(new Vector2(delta.X, -delta.Y));
        if (!PixelRect.Contains(center.Floored()))
            return;

        var ink = Color.LightCyan;
        var radius = 6f * UIScale;
        handle.DrawLine(center - Vector2.UnitX * radius, center + Vector2.UnitX * radius, ink);
        handle.DrawLine(center - Vector2.UnitY * radius, center + Vector2.UnitY * radius, ink);
        var name = EntManager.GetComponent<MetaDataComponent>(_shuttleEntity.Value).EntityName;
        var label = handle.GetDimensions(Font, name, UIScale);
        handle.DrawString(Font, center + new Vector2(-label.X / 2f, radius), name, UIScale, ink);
    }
}
