using System.Windows.Controls;
using LyleClip.App.Controls;
using LyleClip.Core.Clips;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>卡片的右键菜单。在多选范围内右键作用于全部选中项,否则只作用于被点的这一条。</summary>
internal static class ClipContextMenu
{
    public static ContextMenu Build(PanelViewModel model, ClipItem item)
    {
        var targets = model.ContextTargets(item);
        var menu = new ContextMenu();
        if (targets.Count > 1) AddForSeveral(menu.Items, model, targets);
        else AddForOne(menu.Items, model, item);
        return menu;
    }

    private static void AddForOne(ItemCollection items, PanelViewModel model, ClipItem item)
    {
        var isTextual = item.Kind is not (ClipKind.Image or ClipKind.File);
        items.Add(MenuItems.Create(item.Title is null ? Strings.ItemAddTitle : Strings.ItemEditTitle, () => model.Actions.EditTitle(item)));
        if (isTextual) items.Add(MenuItems.Create(Strings.ItemEditText, () => model.Actions.EditText(item)));
        items.Add(AddToList(model, [item]));
        items.Add(new Separator());
        items.Add(MenuItems.Create(Strings.ItemPaste, () => model.Paste(item, PasteMode.Original)));
        if (isTextual) items.Add(MenuItems.Create(Strings.ItemPastePlain, () => model.Paste(item, PasteMode.PlainText)));
        items.Add(MenuItems.Create(Strings.ItemCopy, () => model.Copy([item], PasteMode.Original)));

        var actions = ClipItemActions.Available(item.Kind);
        if (actions.Count > 0)
        {
            items.Add(new Separator());
            foreach (var action in actions) items.Add(MenuItems.Create(UiText.ItemActionName(action), () => model.Actions.PerformItemAction(action, item)));
        }
        items.Add(new Separator());
        items.Add(MenuItems.Create(Strings.ItemDelete, () => model.Delete(item)));
    }

    private static void AddForSeveral(ItemCollection items, PanelViewModel model, IReadOnlyList<ClipItem> targets)
    {
        items.Add(AddToList(model, targets));
        items.Add(new Separator());
        items.Add(MenuItems.Create(UiText.PasteMany(targets.Count), () => model.Paste(targets, PasteMode.Original)));
        items.Add(MenuItems.Create(Strings.ItemPastePlain, () => model.Paste(targets, PasteMode.PlainText)));
        items.Add(MenuItems.Create(UiText.CopyMany(targets.Count), () => model.Copy(targets, PasteMode.Original)));

        var asList = new MenuItem { Header = Strings.ItemPasteAsList };
        asList.Items.Add(MenuItems.Create(Strings.PasteListDash, () => model.Paste(targets, PasteMode.List(ListMarker.Dash))));
        asList.Items.Add(MenuItems.Create(Strings.PasteListStar, () => model.Paste(targets, PasteMode.List(ListMarker.Star))));
        asList.Items.Add(MenuItems.Create(Strings.PasteListNumbered, () => model.Paste(targets, PasteMode.List(ListMarker.Numbered))));
        items.Add(asList);

        items.Add(new Separator());
        items.Add(MenuItems.Create(UiText.DeleteMany(targets.Count), () => model.Delete(targets)));
    }

    /// <summary>手动列表逐个打勾:全部目标都在其中的才打勾,点击把整批加入或整批移出。</summary>
    private static MenuItem AddToList(PanelViewModel model, IReadOnlyList<ClipItem> targets)
    {
        var menu = new MenuItem { Header = Strings.ItemAddToList };
        var members = model.CommonListIds(targets);
        var manualLists = model.Lists.Where(list => !list.IsSmart).ToList();
        foreach (var list in manualLists)
        {
            // 列表名里的下划线在菜单标题里是快捷键标记:用文本控件承载才会原样显示
            var entry = new MenuItem { Header = new TextBlock { Text = list.Name }, IsCheckable = true, IsChecked = members.Contains(list.Id) };
            entry.Click += (_, _) => model.SetMembership(entry.IsChecked, targets, list);
            menu.Items.Add(entry);
        }
        if (manualLists.Count > 0) menu.Items.Add(new Separator());
        menu.Items.Add(MenuItems.Create(Strings.ListNew, model.Actions.NewList));
        return menu;
    }
}
