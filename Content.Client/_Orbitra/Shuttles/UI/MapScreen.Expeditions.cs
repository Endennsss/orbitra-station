using Content.Shared._Orbitra.Expeditions;
using Robust.Shared.Map;

#pragma warning disable IDE0130
namespace Content.Client.Shuttles.UI;

public sealed partial class MapScreen
{
    private MapId? _lastShipMap;
    private (bool Restricted, bool Landed, bool FtlBlocked)? _drive;

    private void RefreshPlanetNavigation()
    {
        if (_entManager.TryGetComponent<TransformComponent>(_shuttleEntity, out var xform) && _lastShipMap != xform.MapID)
        {
            // Следуем за своим бортом при посадке или взлёте, сохраняя просмотр удалённого сектора.
            if (VisibleInTree && (_lastShipMap == null || MapRadar.ViewingMap == _lastShipMap))
                SetMap(xform.MapID, _maps.GetGridPosition(_shuttleEntity.Value));
            else
                MapRadar.ClearPlanetSelection();
            _lastShipMap = xform.MapID;
        }

        var hull = _entManager.GetComponentOrNull<OrbitraExpeditionShipComponent>(_shuttleEntity);
        var landed = hull?.SurfaceSeed != null;
        var restricted = landed || hull is { Visiting: false };
        var blocked = IsFTLBlocked();
        if (_drive == (restricted, landed, blocked))
            return;

        _drive = (restricted, landed, blocked);
        MainDriveStatus.Visible = restricted;
        MapFTLState.Visible = FTLBar.Visible = !restricted;
        if (restricted)
            MainDriveStatus.SetMessage(Loc.GetString(landed ? "orbitra-survey-ftl-grounded" : "orbitra-helm-main-drive"));
        SetFTLAllowed(!blocked && !restricted);
    }
}
