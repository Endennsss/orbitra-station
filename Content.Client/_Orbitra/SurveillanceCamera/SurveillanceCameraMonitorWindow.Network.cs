using System.Linq;
using Content.Shared.DeviceNetwork;
using Robust.Shared.Prototypes;

namespace Content.Client.SurveillanceCamera.UI;

public sealed partial class SurveillanceCameraMonitorWindow
{
    private Dictionary<DeviceAddress, string> _cameras = [];
    private ProtoId<DeviceFrequencyPrototype>? _requestedSubnet;

    private void UpdateNetwork(HashSet<ProtoId<DeviceFrequencyPrototype>> subnets,
        ProtoId<DeviceFrequencyPrototype>? activeSubnet,
        Dictionary<DeviceAddress, string> cameras)
    {
        if (_subnetMap.Count != subnets.Count || !subnets.All(_subnetMap.ContainsKey))
        {
            _subnetMap.Clear();
            SubnetSelector.Clear();
            foreach (var subnet in subnets.OrderBy(s => s.Id, StringComparer.Ordinal))
                _subnetMap.Add(subnet, AddSubnet(subnet));
        }

        SubnetSelector.Disabled = subnets.Count == 0;
        if (subnets.Count == 0 && SubnetSelector.ItemCount == 0)
            SubnetSelector.AddItem(Loc.GetString("surveillance-camera-monitor-ui-no-subnets"));

        var hasSubnet = activeSubnet != null && _subnetMap.ContainsKey(activeSubnet.Value);
        CameraRefreshButton.Disabled = !hasSubnet;
        _cameras = hasSubnet ? cameras : [];
        PopulateCameraList();
        FeedTitle.Text = FeedTitle.ToolTip = _cameras.GetValueOrDefault(_currentAddress) ?? Loc.GetString("orbitra-console-camera-feed");
        FeedSubnet.Visible = hasSubnet;
        if (activeSubnet is {} current && _subnetMap.TryGetValue(current, out var index))
        {
            SubnetSelector.Select(index);
            FeedSubnet.Text = FeedSubnet.ToolTip = Loc.GetString("orbitra-console-feed-subnet", ("network", SubnetName(current)));
            _requestedSubnet = null;
        }
        else if (subnets.Count > 0)
        {
            var next = (ProtoId<DeviceFrequencyPrototype>) SubnetSelector.GetItemMetadata(0)!;
            if (_requestedSubnet != next)
            {
                _requestedSubnet = next;
                SubnetOpened?.Invoke(next);
            }
        }
        else
            _requestedSubnet = null;
    }

    private string SubnetName(ProtoId<DeviceFrequencyPrototype> subnet)
    {
        return _prototypeManager.TryIndex(subnet, out var prototype) && prototype.Name != null
            ? Loc.GetString(prototype.Name)
            : subnet.Id;
    }

    private void PopulateCameraList()
    {
        var query = CameraSearch.Text.Trim();
        var rows = _cameras.Select(pair => (pair.Key.AddressId, $"{pair.Value} · {pair.Key}"))
            .Where(row => row.Item2.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        SubnetList.SetRows<int>(rows, _currentAddress.IsValid() ? _currentAddress.AddressId : null);
        NoCameras.Text = Loc.GetString(query.Length == 0 ? "orbitra-console-no-cameras" : "orbitra-console-no-camera-matches");
        NoCameras.Visible = SubnetList.Count == 0;
    }
}
