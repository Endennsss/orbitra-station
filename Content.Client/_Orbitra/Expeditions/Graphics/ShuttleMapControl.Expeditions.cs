using System.Numerics;
using Content.Shared._Orbitra.Expeditions;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;

#pragma warning disable IDE0130
namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleMapControl
{
    private (Vector2 Position, OrbitraSurveyContact? Planet)? _planetPress;
    internal OrbitraSurveyContact? SelectedPlanet { get; private set; }
    internal event Action? PlanetSelectionChanged;

    internal List<OrbitraSurveyContact>? GetChartedPlanets()
    {
        return EntManager.GetComponentOrNull<OrbitraExpeditionSkyComponent>(_mapSystem.GetMapOrInvalid(ViewingMap))?.Planets;
    }

    private bool HasLandedShipOnMap()
    {
        return EntManager.TryGetComponent<OrbitraExpeditionShipComponent>(_shuttleEntity, out var hull) &&
               hull.SurfaceSeed != null &&
               EntManager.TryGetComponent<TransformComponent>(_shuttleEntity, out var xform) && xform.MapID == ViewingMap;
    }

    private Vector2 GetPlanetCenter(OrbitraSurveyContact planet)
    {
        var delta = planet.Position - Offset;
        return ScalePosition(new Vector2(delta.X, -delta.Y));
    }

    internal void ClearPlanetSelection()
    {
        _planetPress = null;
        SelectedPlanet = null;
        PlanetSelectionChanged?.Invoke();
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function == EngineKeyFunctions.UIClick && !FtlMode && !InFtl && ViewingMap != MapId.Nullspace)
            _planetPress = (args.RelativePixelPosition, GetPlanetAt(args.RelativePixelPosition));
    }

    private void CancelPlanetDrag(Vector2 position)
    {
        var threshold = 5f * UIScale;
        if (_planetPress is {} press && Vector2.DistanceSquared(press.Position, position) > threshold * threshold)
            _planetPress = null;
    }

    private void FinishPlanetClick(GUIBoundKeyEventArgs args)
    {
        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        CancelPlanetDrag(args.RelativePixelPosition);
        var press = _planetPress;
        _planetPress = null;
        if (press == null || FtlMode || InFtl || !PixelSizeBox.Contains(args.RelativePixelPosition.Floored()))
            return;

        var planet = GetPlanetAt(args.RelativePixelPosition);
        if (press.Value.Planet != planet || SelectedPlanet == planet)
            return;

        SelectedPlanet = planet;
        PlanetSelectionChanged?.Invoke();
    }

    private OrbitraSurveyContact? GetPlanetAt(Vector2 position)
    {
        if (GetChartedPlanets() is not {} contacts)
            return null;

        var radius = (PlanetIconRadius + 2f) * UIScale;
        var nearest = radius * radius;
        OrbitraSurveyContact? hit = null;
        foreach (var planet in contacts)
        {
            if (planet.Map != ViewingMap)
                continue;

            var center = GetPlanetCenter(planet);
            var distance = Vector2.DistanceSquared(center, position);
            if (distance > nearest || !IsPlanetMarkerVisible(center))
                continue;

            nearest = distance;
            hit = planet;
        }
        return hit;
    }

    private void DrawChartedPlanets(DrawingHandleScreen handle, List<OrbitraSurveyContact>? planets)
    {
        if (planets == null)
            return;

        foreach (var planet in planets)
        {
            if (planet.Map != ViewingMap)
                continue;

            DrawChartedPlanet(handle, GetPlanetCenter(planet), planet, selected: planet == SelectedPlanet, drawBearing: false);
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
