using System.Numerics;
using Content.Client._Orbitra.Stylesheets;
using Content.Shared._Orbitra.Expeditions;
using Robust.Client.Graphics;
using Robust.Shared.Map;

#pragma warning disable IDE0130
namespace Content.Client.Shuttles.UI;

public partial class BaseShuttleControl
{
    protected void DrawChartedPlanet(DrawingHandleScreen handle, Vector2 center, OrbitraSurveyContact planet,
        bool selected, bool drawBearing)
    {
        var ink = selected ? OrbitraPalettes.Highlight.Text : OrbitraPalettes.IconNormal;
        var midpoint = (Vector2) PixelSize / 2f;
        var bounds = midpoint - new Vector2(8f * UIScale);
        if (bounds.X <= 0 || bounds.Y <= 0)
            return;

        var delta = center - midpoint;
        var scale = MathF.Max(MathF.Abs(delta.X) / bounds.X, MathF.Abs(delta.Y) / bounds.Y);
        var labelAt = center + new Vector2(0, 9f * UIScale);
        if (scale > 1f)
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
            var dot = 4f * UIScale;
            handle.DrawCircle(center, dot, ink, false);
            handle.DrawLine(center - new Vector2(dot * 1.65f, -dot * 0.6f),
                center + new Vector2(dot * 1.65f, -dot * 0.6f), ink);
            if (selected)
            {
                var radius = OrbitraSurveyNavigation.LandingRadius * MinimapScale;
                handle.DrawCircle(center, radius, ink.WithAlpha(0.35f), false);
            }
        }

        var size = handle.GetDimensions(Font, planet.Name, UIScale);
        var label = Vector2.Clamp(labelAt - new Vector2(size.X * 0.5f, 0), Vector2.Zero,
            Vector2.Max(Vector2.Zero, (Vector2) PixelSize - size));
        handle.DrawString(Font, label, planet.Name, UIScale, ink);
    }
}

public sealed partial class ShuttleNavControl
{
    public bool OrbitraExpeditionNavigation { get; set; }
    public int? OrbitraSelectedContactId { get; set; }

    private void DrawOrbitraSurvey(DrawingHandleScreen handle, EntityUid? grid, MapCoordinates radar, Matrix3x2 worldToView)
    {
        if (!OrbitraExpeditionNavigation)
            return;

        var contacts = EntManager.TryGetComponent<OrbitraExpeditionShipComponent>(grid, out var ship)
            ? ship.Contacts
            : EntManager.GetComponentOrNull<OrbitraExpeditionSkyComponent>(Maps.GetMapOrInvalid(radar.MapId))?.Planets;
        if (contacts == null)
            return;

        foreach (var contact in contacts)
        {
            if (contact.Map == radar.MapId)
                DrawChartedPlanet(handle, Vector2.Transform(contact.Position, worldToView), contact,
                    contact.Id == OrbitraSelectedContactId, drawBearing: true);
        }
    }
}
