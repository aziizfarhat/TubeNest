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

        menu.Items.Add(CreateItem("Channel.OpenOnYouTube", nameof(ChannelViewModel.OpenCommand)));
        menu.Items.Add(CreateItem("Channel.CopyUrl", nameof(ChannelViewModel.CopyUrlCommand)));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateItem("Channel.Edit", nameof(ChannelViewModel.EditCommand)));
        menu.Items.Add(CreateItem(
            "Channel.ChangeCategory",
            nameof(ChannelViewModel.ChangeCategoryCommand)));

        var favorite = new MenuItem();
        favorite.Bind(
            MenuItem.HeaderProperty,
            new Binding(nameof(ChannelViewModel.FavoriteActionLabel)));
        favorite.Bind(
            MenuItem.CommandProperty,
            new Binding(nameof(ChannelViewModel.ToggleFavoriteCommand)));
        menu.Items.Add(favorite);

        menu.Items.Add(new Separator());

        var refresh = new MenuItem { IsEnabled = false };
        refresh.Bind(MenuItem.HeaderProperty, LocalizedBinding("Channel.RefreshMetadata"));
        refresh.Bind(ToolTip.TipProperty, LocalizedBinding("Tooltip.RefreshMetadata"));
        ToolTip.SetShowOnDisabled(refresh, true);
        menu.Items.Add(refresh);

        menu.Items.Add(CreateItem("Channel.Delete", nameof(ChannelViewModel.DeleteCommand)));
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
