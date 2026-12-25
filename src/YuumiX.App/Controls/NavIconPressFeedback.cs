using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace YuumiX.App.Controls;

/// <summary>
/// 侧边栏菜单项的视觉辅助：定位图标宿主、向上回溯所属菜单项。
///
/// 这些能力都作用在 <see cref="NavigationView"/> 的**模板内部元素**上，
/// 只能用命令式视觉树遍历完成——Reactor 的虚拟树里没有「模板内图标宿主」这一层节点。
/// </summary>
internal static class NavItemVisuals
{
    /// <summary>
    /// 找菜单项里的图标本体（或其 <c>ContentPresenter</c> 宿主）。
    ///
    /// 三条识别路径按精确度排序：<c>IconElement</c> 本体 → 其 <c>ContentPresenter</c> 宿主
    /// （模板里叫 <c>IconPresenter</c>，但名字并非公开契约，因此再兜一层名字匹配）。
    ///
    /// 之所以不按内边距估算位置：图标在收起态（栏内居中）与展开态（16px 内边距）的位置完全不同，
    /// 任何写死的偏移都只会在其中一种状态下正确——实测展开态会偏到图标上方。
    /// </summary>
    internal static FrameworkElement? FindIconHost(DependencyObject root)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is IconElement icon)
            {
                return icon;
            }

            if (child is ContentPresenter { Content: IconElement } host)
            {
                return host;
            }

            if (child is FrameworkElement { Name: "IconPresenter" } named)
            {
                return named;
            }

            if (FindIconHost(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    /// <summary>
    /// 从指针事件的 <c>OriginalSource</c> 向上回溯所属的 <see cref="NavigationViewItem"/>。
    ///
    /// 命中点常常是项内部的 TextBlock 或图标本体，必须先回溯到项本身才能判断「按的是哪一项」；
    /// 回溯不到项时返回 <c>null</c>（例如按在导航栏空白处或折叠开关上）。
    /// </summary>
    internal static NavigationViewItem? FindOwningItem(DependencyObject? source)
    {
        var current = source;
        while (current is not null)
        {
            if (current is NavigationViewItem item)
            {
                return item;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }
}
