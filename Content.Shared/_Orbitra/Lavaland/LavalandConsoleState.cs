using Robust.Shared.Serialization;

namespace Content.Shared._Orbitra.Lavaland;

[Serializable, NetSerializable]
public enum LavalandSide : byte
{
    Station,
    Outpost,
}

[Serializable, NetSerializable]
public enum LavalandShipLocation : byte
{
    Unknown,
    CargoDock,
    StationSpace,
    Lavaland,
    Away,
}

[Serializable, NetSerializable]
public enum OrbitraLavalandUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class OrbitraLavalandRequestMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class LavalandConsoleState(LavalandShipLocation location, Vector2i? homePosition,
    Vector2i? shipPosition, bool canRequest) : BoundUserInterfaceState
{
    public readonly LavalandShipLocation Location = location;
    public readonly Vector2i? HomePosition = homePosition;
    public readonly Vector2i? ShipPosition = shipPosition;
    public readonly bool CanRequest = canRequest;

    public override bool Equals(object? obj) => obj is LavalandConsoleState other &&
        Location == other.Location && HomePosition == other.HomePosition &&
        ShipPosition == other.ShipPosition && CanRequest == other.CanRequest;

    public override int GetHashCode() => HashCode.Combine(Location, HomePosition, ShipPosition, CanRequest);
}
