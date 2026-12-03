using Content.Shared.Power;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;
using Content.Client._Orbitra.UserInterface; // Orbitra-Edit
using System.Numerics;

namespace Content.Client.Power;

public sealed partial class PowerMonitoringWindow
{
    private SpriteSpecifier.Texture _sourceIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/PowerMonitoring/source_arrow.png"));
    private SpriteSpecifier.Texture _loadIconPath = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/PowerMonitoring/load_arrow.png"));

    private bool _autoScrollActive = false;
    private bool _autoScrollAwaitsUpdate = false;

    public void UpdateWindowEntryButton(NetEntity netEntity, PowerMonitoringButton button, PowerMonitoringConsoleEntry entry)
    {
        // Orbitra edit start
        button.Pressed = netEntity == _focusEntity;
        if (entry.MetaData == null || !netEntity.IsValid())
        {
            button.Disabled = true;
            button.TextureRect.Texture = null;
            button.NameLocalized.Text = Loc.GetString("orbitra-engineering-device-pending");
            button.ToolTip = button.NameLocalized.Text;
            button.PowerValue.Text = string.Empty;
            button.BatteryPercentage.Visible = button.BatteryLevel.Visible = false;
            return;
        }
        button.Disabled = false;
        // Orbitra edit end

        // Update sprite
        if (entry.MetaData.Value.SpritePath != string.Empty && entry.MetaData.Value.SpriteState != string.Empty)
            button.TextureRect.Texture = _spriteSystem.Frame0(new SpriteSpecifier.Rsi(new ResPath(entry.MetaData.Value.SpritePath), entry.MetaData.Value.SpriteState));

        // Orbitra added start
        else
            button.TextureRect.Texture = null;
        // Orbitra added end

        // Update name
        // no Loc.GetString, as the name already gets localized in PowerMonitoringConsoleSystem
        var name = entry.MetaData.Value.EntityName;
        button.NameLocalized.Text = name;

        // Update tool tip
        button.ToolTip = name;

        // Update power value
        // Don't use SI prefixes, just give the number in W, so that it is readily apparent which consumer is using a lot of power.
        button.PowerValue.Text = Loc.GetString("power-monitoring-window-button-value", ("value", Math.Round(entry.PowerValue).ToString("N0")));

        // Update battery level if applicable
        if (entry.BatteryLevel != null)
        {
            button.BatteryLevel.Value = entry.BatteryLevel.Value;
            button.BatteryLevel.Visible = true;

            button.BatteryPercentage.Text = entry.BatteryLevel.Value.ToString("P0");
            button.BatteryPercentage.Visible = true;

            // Set progress bar color based on percentage
            var color = Color.FromHsv(new Vector4(entry.BatteryLevel.Value * 0.33f, 1, 1, 1));

            button.BatteryLevel.ForegroundStyleBoxOverride = new StyleBoxFlat { BackgroundColor = color };
        }
        else
        {
            button.BatteryLevel.Visible = false;
            button.BatteryPercentage.Visible = false;
        }
    }

    private void ButtonAction(PowerMonitoringWindowBaseEntry entry, BoxContainer masterContainer)
    {
        // Toggle off button?
        if (entry.NetEntity == _focusEntity)
        {
            // Orbitra edit start
            entry.Button.Pressed = false;
            _focusEntity = null;
            if (entry is PowerMonitoringWindowEntry selected)
                selected.MainContainer.Visible = false;
            FilterDevices();
            // Orbitra edit end

            // Request an update from the power monitoring system
            SendPowerMonitoringConsoleMessageAction?.Invoke(null, entry.Entry.Group);

            return;
        }

        // Otherwise, toggle on
        entry.Button.Pressed = true; // Orbitra-Edit

        ActivateAutoScrollToFocus();

        // Toggle off the old button (if applicable)
        if (_focusEntity != null)
        {
            foreach (PowerMonitoringWindowEntry sibling in masterContainer.Children)
            {
                if (sibling.NetEntity == _focusEntity)
                {
                    // Orbitra edit start
                    sibling.Button.Pressed = false;
                    sibling.MainContainer.Visible = false;
                    // Orbitra edit end
                    break;
                }
            }
        }

        // Center the nav map on selected entity
        _focusEntity = entry.NetEntity;

        // Orbitra edit start
        if (NavMap.TrackedEntities.TryGetValue(entry.NetEntity, out var blip))
            NavMap.CenterToCoordinates(blip.Coordinates);

        SelectGroupAndRequestFocus(entry.Entry.Group);
        // Orbitra edit end
    }

    private void ActivateAutoScrollToFocus()
    {
        _autoScrollActive = false;
        _autoScrollAwaitsUpdate = true;
    }

    private void AutoScrollToFocus()
    {
        // Orbitra edit start
        if (_autoScrollActive && OrbitraEngineeringConsole.ScrollToSelection(CurrentDeviceList,
                c => c is PowerMonitoringWindowEntry row && row.NetEntity == _focusEntity))
        // Orbitra edit end
            _autoScrollActive = false;
    }

    private void UpdateWarningLabel(PowerMonitoringFlags flags)
    {
        if (flags == PowerMonitoringFlags.None)
        {
            SystemWarningPanel.Visible = false;
            return;
        }

        var msg = new FormattedMessage();

        if ((flags & PowerMonitoringFlags.RoguePowerConsumer) != 0)
        {
            SystemWarningPanel.PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = Color.Red,
                BorderColor = Color.DarkRed,
                BorderThickness = new Thickness(2),
            };

            msg.AddMarkupOrThrow(Loc.GetString("power-monitoring-window-rogue-power-consumer"));
            SystemWarningPanel.Visible = true;
        }

        else if ((flags & PowerMonitoringFlags.PowerNetAbnormalities) != 0)
        {
            SystemWarningPanel.PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = Color.Orange,
                BorderColor = Color.DarkOrange,
                BorderThickness = new Thickness(2),
            };

            msg.AddMarkupOrThrow(Loc.GetString("power-monitoring-window-power-net-abnormalities"));
            SystemWarningPanel.Visible = true;
        }

        SystemWarningLabel.SetMessage(msg);
    }

    private void SwitchTabsBasedOnPowerMonitoringConsoleGroup(PowerMonitoringConsoleGroup group)
    {
        switch (group)
        {
            case PowerMonitoringConsoleGroup.Generator:
                MasterTabContainer.CurrentTab = 0; break;
            case PowerMonitoringConsoleGroup.SMES:
                MasterTabContainer.CurrentTab = 1; break;
            case PowerMonitoringConsoleGroup.Substation:
                MasterTabContainer.CurrentTab = 2; break;
            case PowerMonitoringConsoleGroup.APC:
                MasterTabContainer.CurrentTab = 3; break;
        }
    }

    private PowerMonitoringConsoleGroup GetCurrentPowerMonitoringConsoleGroup()
    {
        return (PowerMonitoringConsoleGroup) MasterTabContainer.CurrentTab;
    }
}

public sealed class PowerMonitoringWindowEntry : PowerMonitoringWindowBaseEntry
{
    public BoxContainer MainContainer;
    public BoxContainer SourcesContainer;
    public BoxContainer LoadsContainer;

    public PowerMonitoringWindowEntry(PowerMonitoringConsoleEntry entry) : base(entry)
    {
        Entry = entry;

        // Alignment
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;

        // Update selection button
        AddChild(Button);

        // Grid container to hold sub containers
        MainContainer = new BoxContainer()
        {
            Orientation = LayoutOrientation.Vertical,
            HorizontalExpand = true,
            Margin = new Thickness(8, 0, 0, 0),
            Visible = false,
        };

        AddChild(MainContainer);

        // Grid container to hold the list of sources when selected
        SourcesContainer = new BoxContainer()
        {
            Orientation = LayoutOrientation.Vertical,
            HorizontalExpand = true,
        };

        MainContainer.AddChild(SourcesContainer);

        // Grid container to hold the list of loads when selected
        LoadsContainer = new BoxContainer()
        {
            Orientation = LayoutOrientation.Vertical,
            HorizontalExpand = true,
        };

        MainContainer.AddChild(LoadsContainer);
    }
}

public sealed class PowerMonitoringWindowSubEntry : PowerMonitoringWindowBaseEntry
{
    public TextureRect? Icon;

    public PowerMonitoringWindowSubEntry(PowerMonitoringConsoleEntry entry) : base(entry)
    {
        Orientation = LayoutOrientation.Horizontal;
        HorizontalExpand = true;

        // Source/load icon
        Icon = new TextureRect()
        {
            VerticalAlignment = VAlignment.Center,
            Margin = new Thickness(0, 0, 2, 0),
        };

        AddChild(Icon);

        // Selection button
        AddChild(Button);
    }
}

public abstract class PowerMonitoringWindowBaseEntry : BoxContainer
{
    public NetEntity NetEntity;
    public PowerMonitoringConsoleEntry Entry;
    public PowerMonitoringButton Button;

    public PowerMonitoringWindowBaseEntry(PowerMonitoringConsoleEntry entry)
    {
        NetEntity = entry.NetEntity; // Orbitra-Edit
        Entry = entry;

        // Add selection button (properties set by derivative classes)
        Button = new PowerMonitoringButton();
    }
}

public sealed class PowerMonitoringButton : OrbitraButton // Orbitra-Edit
{
    public BoxContainer MainContainer;
    public TextureRect TextureRect;
    public Label NameLocalized;

    public ProgressBar BatteryLevel;
    public PanelContainer BackgroundPanel;
    public Label BatteryPercentage;

    public Label PowerValue;

    public PowerMonitoringButton()
    {
        // Orbitra added start
        ToggleMode = true;
        AddStyleClass("OrbitraConsoleRow");
        // Orbitra added end
        HorizontalExpand = true;
        VerticalExpand = true;
        Margin = new Thickness(0f, 1f, 0f, 1f);

        MainContainer = new BoxContainer()
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SetHeight = 32f,
        };

        AddChild(MainContainer);

        TextureRect = new TextureRect()
        {
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            SetSize = new Vector2(32f, 32f),
            Margin = new Thickness(0f, 0f, 5f, 0f),
        };

        MainContainer.AddChild(TextureRect);

        NameLocalized = new Label()
        {
            HorizontalExpand = true,
            ClipText = true,
        };

        MainContainer.AddChild(NameLocalized);

        BatteryLevel = new ProgressBar()
        {
            SetWidth = 47f,
            SetHeight = 20f,
            Margin = new Thickness(15, 0, 0, 0),
            MaxValue = 1,
            Visible = false,
            BackgroundStyleBoxOverride = new StyleBoxFlat { BackgroundColor = Color.Black },
        };

        MainContainer.AddChild(BatteryLevel);

        BackgroundPanel = new PanelContainer
        {
            // Draw a half-transparent box over the battery level to make the text more readable.
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = new Color(0, 0, 0, 0.9f)
            },
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            HorizontalExpand = true,
            VerticalExpand = true,
            // Box is undersized perfectly compared to the progress bar, so a little bit of the unaffected progress bar is visible.
            SetSize = new Vector2(43f, 16f)
        };

        BatteryLevel.AddChild(BackgroundPanel);

        BatteryPercentage = new Label()
        {
            VerticalAlignment = VAlignment.Center,
            HorizontalAlignment = HAlignment.Center,
            Align = Label.AlignMode.Center,
            SetWidth = 45f,
            MinWidth = 20f,
            Margin = new Thickness(10, -4, 10, 0),
            ClipText = true,
            Visible = false,
        };

        BackgroundPanel.AddChild(BatteryPercentage);

        PowerValue = new Label()
        {
            HorizontalAlignment = HAlignment.Right,
            Align = Label.AlignMode.Right,
            SetWidth = 80f,
            Margin = new Thickness(10, 0, 0, 0),
            ClipText = true,
        };

        MainContainer.AddChild(PowerValue);
    }
}
