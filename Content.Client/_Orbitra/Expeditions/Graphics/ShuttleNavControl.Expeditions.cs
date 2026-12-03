using System.Numerics;
using Content.Client._Orbitra.Stylesheets;
using Content.Shared._Orbitra.Expeditions;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

#pragma warning disable IDE0130
namespace Content.Client.Shuttles.UI;

public partial class BaseShuttleControl
{
    protected const float PlanetIconRadius = 15f;
    [Dependency] private IPrototypeManager _planetPrototypes = default!;

    protected bool IsPlanetMarkerVisible(Vector2 center)
    {
        var margin = new Vector2(PlanetIconRadius * UIScale);
        return center.X >= margin.X && center.Y >= margin.Y &&
               center.X <= PixelWidth - margin.X && center.Y <= PixelHeight - margin.Y;
    }

    protected void DrawChartedPlanet(DrawingHandleScreen handle, Vector2 center, OrbitraSurveyContact planet,
        bool selected, bool drawBearing)
    {
        var ink = selected ? OrbitraPalettes.Highlight.Text : OrbitraPalettes.IconNormal;
        var midpoint = (Vector2) PixelSize / 2f;
        var iconRadius = PlanetIconRadius * UIScale;
        var bounds = midpoint - new Vector2(iconRadius);
        if (bounds.X <= 0 || bounds.Y <= 0)
            return;

        var delta = center - midpoint;
        var scale = MathF.Max(MathF.Abs(delta.X) / bounds.X, MathF.Abs(delta.Y) / bounds.Y);
        var size = handle.GetDimensions(Font, planet.Name, UIScale);
        var labelAt = center - new Vector2(0, iconRadius + size.Y + 3f * UIScale);
        if (labelAt.Y < 0)
            labelAt.Y = center.Y + iconRadius + 2f * UIScale;
        if (!IsPlanetMarkerVisible(center))
        {
            if (!drawBearing)
                return;

            var tip = midpoint + delta / scale;
            var direction = Vector2.Normalize(delta);
            var rear = tip - direction * (9f * UIScale);
            var wing = new Vector2(-direction.Y, direction.X) * (4f * UIScale);
            handle.DrawLine(rear + wing, tip, ink);
            handle.DrawLine(rear - wing, tip, ink);
            if (!selected)
                return;
            labelAt = rear - direction * (8f * UIScale);
        }
        else
        {
            if (selected)
            {
                var radius = OrbitraSurveyNavigation.LandingRadius * MinimapScale;
                handle.DrawCircle(center, radius, ink.WithAlpha(0.35f), false);
                var tick = new Vector2(iconRadius + 3f * UIScale, 0f);
                var mark = new Vector2(4f * UIScale, 0f);
                handle.DrawLine(center - tick - mark, center - tick, ink);
                handle.DrawLine(center + tick, center + tick + mark, ink);
            }
            ProtoId<ShaderPrototype> icon = planet.Biome switch
            {
                "Lava" => "OrbitraSectorPlanetLava",
                "Snow" => "OrbitraSectorPlanetSnow",
                "Grasslands" => "OrbitraSectorPlanetGrasslands",
                _ => "OrbitraSectorPlanetRock",
            };
            handle.UseShader(_planetPrototypes.Index(icon).Instance());
            var extent = new Vector2(iconRadius);
            handle.DrawRect(new UIBox2(center - extent, center + extent), Color.White);
            handle.UseShader(null);
        }

        var label = Vector2.Clamp(labelAt - new Vector2(size.X * 0.5f, 0), Vector2.Zero,
            Vector2.Max(Vector2.Zero, (Vector2) PixelSize - size));
        handle.DrawString(Font, label, planet.Name, UIScale, ink);
    }
}

public sealed partial class ShuttleNavControl
{
    public bool OrbitraExpeditionNavigation { get; set; }
    public OrbitraSurveyContact? OrbitraSelectedContact { get; set; }

    private void DrawOrbitraSurvey(DrawingHandleScreen handle, EntityUid? grid, MapCoordinates radar, Matrix3x2 worldToView)
    {
        if (!OrbitraExpeditionNavigation)
            return;

        var contacts = EntManager.TryGetComponent<OrbitraExpeditionShipComponent>(grid, out var ship) && !ship.Visiting
            ? ship.Contacts
            : EntManager.GetComponentOrNull<OrbitraExpeditionSkyComponent>(Maps.GetMapOrInvalid(radar.MapId))?.Planets;
        if (contacts == null)
            return;

        foreach (var contact in contacts)
        {
            if (contact.Map == radar.MapId)
                DrawChartedPlanet(handle, Vector2.Transform(contact.Position, worldToView), contact,
                    contact == OrbitraSelectedContact, drawBearing: true);
        }
    }
}
