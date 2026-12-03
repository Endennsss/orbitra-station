// SPDX-License-Identifier: MIT

using System.Linq;
using Content.Shared.Xenoarchaeology.Artifact.Components;

namespace Content.Client.Xenoarchaeology.Ui;

public sealed partial class AnalysisConsoleMenu
{
    private EntityUid? _displayedArtifact;
    private bool _waitingForNodes;
    private TimeSpan _nextNodeCheck;

    private void RefreshPendingNodes()
    {
        if (!_waitingForNodes || _timing.CurTime < _nextNodeCheck)
            return;

        _nextNodeCheck = _timing.CurTime + TimeSpan.FromSeconds(0.5);
        if (_artifactAnalyzer.TryGetArtifactFromConsole(_owner, out var sample) && _xenoArtifact.GetAllNodes(sample.Value).Any())
            Update(_owner);
    }

    private void UpdateArtifactDisplay(Entity<XenoArtifactComponent>? artifact, string missingMessage)
    {
        if (_displayedArtifact != artifact?.Owner)
        {
            _displayedArtifact = artifact?.Owner;
            _hideExtractInfoIn = null;
            ExtractContainer.Visible = false;
            NodeViewContainer.Visible = true;
            Pages.ShowList();
        }

        ArtifactView.SetEntity(artifact);
        BackPanel.Visible = artifact != null;
        if (artifact is { } sample)
            ArtifactName.SetMessage(_ent.GetComponent<MetaDataComponent>(sample).EntityName);

        GraphControl.SetArtifact(artifact);
        var hasNodes = artifact != null && _xenoArtifact.GetAllNodes(artifact.Value).Any();
        Pages.Visible = hasNodes;
        NoArtiLabel.Visible = EmptyPanel.Visible = !hasNodes;
        if (!hasNodes)
            NoArtiLabel.SetMessage(Loc.GetString(artifact == null ? missingMessage : "node-scan-no-data"));
    }
}
