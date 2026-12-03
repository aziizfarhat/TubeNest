using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>
/// The channel action menu. Cards, list rows and the three-dot buttons all instantiate this
/// class, so every menu is built from the single definition in
/// <see cref="ChannelActionsMenuDefinition"/> and they can never diverge.
/// </summary>
public sealed class ChannelActionsMenu : MenuFlyout
{
    public ChannelActionsMenu() => ChannelActionsMenuDefinition.Build(this);
}

/// <summary>Single source of truth for the channel action menu structure.</summary>
public static class ChannelActionsMenuDefinition
{
    public static void Build(MenuFlyout menu)
    {
        ArgumentNullException.ThrowIfNull(menu);

        menu.Items.Add(CreateSingleActionItem(
            "Channel.OpenOnYouTube",
            nameof(ChannelViewModel.OpenCommand)));
        menu.Items.Add(CreateSingleActionItem(
            "Channel.CopyUrl",
            nameof(ChannelViewModel.CopyUrlCommand)));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateSingleActionItem(
            "Channel.Edit",
            nameof(ChannelViewModel.EditCommand)));
        menu.Items.Add(CreateItem(
            "Channel.ChangeCategory",
            nameof(ChannelViewModel.ChangeCategoryCommand)));

        var moveSeparator = new Separator();
        moveSeparator.Bind(
            Separator.IsVisibleProperty,
            new Binding(nameof(ChannelViewModel.CanReorder)));
        menu.Items.Add(moveSeparator);

        var moveUp = CreateItem("Channel.MoveUp", nameof(ChannelViewModel.MoveUpCommand));
        moveUp.Bind(
            MenuItem.IsVisibleProperty,
            new Binding(nameof(ChannelViewModel.CanReorder)));
        moveUp.Bind(
            MenuItem.IsEnabledProperty,
            new Binding(nameof(ChannelViewModel.CanMoveUp)));
        menu.Items.Add(moveUp);

        var moveDown = CreateItem("Channel.MoveDown", nameof(ChannelViewModel.MoveDownCommand));
        moveDown.Bind(
            MenuItem.IsVisibleProperty,
            new Binding(nameof(ChannelViewModel.CanReorder)));
        moveDown.Bind(
            MenuItem.IsEnabledProperty,
            new Binding(nameof(ChannelViewModel.CanMoveDown)));
        menu.Items.Add(moveDown);

        var favoriteSeparator = new Separator();
        favoriteSeparator.Bind(
            Separator.IsVisibleProperty,
            new Binding(nameof(ChannelViewModel.CanReorder)));
        menu.Items.Add(favoriteSeparator);

        var favorite = new MenuItem();
        favorite.Bind(
            MenuItem.HeaderProperty,
            new Binding(nameof(ChannelViewModel.FavoriteActionLabel)));
        favorite.Bind(
            MenuItem.CommandProperty,
            new Binding(nameof(ChannelViewModel.ToggleFavoriteCommand)));
        menu.Items.Add(favorite);

        menu.Items.Add(new Separator());

        var refresh = CreateSingleActionItem(
            "Channel.RefreshMetadata",
            nameof(ChannelViewModel.RefreshMetadataCommand),
            nameof(ChannelViewModel.RefreshMetadataTooltip));
        menu.Items.Add(refresh);

        menu.Items.Add(CreateItem("Channel.Delete", nameof(ChannelViewModel.DeleteCommand)));
    }

    /// <summary>
    /// An action that only makes sense for one channel. When a group is selected the command is
    /// disabled and its tooltip explains why, instead of silently doing nothing.
    /// </summary>
    private static MenuItem CreateSingleActionItem(
        string headerKey,
        string commandProperty,
        string tooltipProperty = nameof(ChannelViewModel.SingleActionDisabledTooltip))
    {
        var item = CreateItem(headerKey, commandProperty);
        item.SetValue(ToolTip.ShowOnDisabledProperty, true);
        item.Bind(ToolTip.TipProperty, new Binding(tooltipProperty));
        return item;
    }

    private static MenuItem CreateItem(string headerKey, string commandProperty)
    {
        var item = new MenuItem();
        item.Bind(MenuItem.HeaderProperty, LocalizedBinding(headerKey));
        item.Bind(MenuItem.CommandProperty, new Binding(commandProperty));
        return item;
    }

    private static Binding LocalizedBinding(string key) =>
        new(nameof(LocalizedString.Value))
        {
            Source = LocalizationHost.Current[key],
            Mode = BindingMode.OneWay,
        };
}
