// SPDX-License-Identifier: MIT

using System.Numerics;

namespace Content.Client.Xenoarchaeology.Ui;

public sealed partial class XenoArtifactGraphControl
{
    private static readonly Color SelectionColor = Color.FromHex("#80B4F2");

    public EntityUid? SelectedNode { get; set; }

    private void UpdateGraphExtent(float segmentWidths, int segments, int depth)
    {
        // Минимальный холст выдерживает диаметр узлов при прокрутке большого графа.
        var extent = new Vector2(
            segmentWidths + Math.Max(0, segments - 1) * MinXSegmentSpacing,
            NodeDiameter + depth * (NodeDiameter + MinYSpacing)) / UIScale;
        if (MinSize != extent)
            MinSize = extent;
    }
}
