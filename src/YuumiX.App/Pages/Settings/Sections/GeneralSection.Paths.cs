using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using YuumiX.App.Controls;
using YuumiX.App.Services;
using YuumiX.App.Theming;
using YuumiX.Core.Features.Tools;
using YuumiX.Core.Persistence;
using static Microsoft.UI.Reactor.Factories;

namespace YuumiX.App.Pages.Settings.Sections;

/// <summary>
/// 「通用设置」分组的客户端路径卡（partial，R14 行数拆分）：
/// 路径条目编辑、WeGame 启动项与自动检测/浏览入口。
/// </summary>
internal static partial class GeneralSection
{
    private static Element LolPathCard(SettingsUi ui, PathEditUi? pathEdit, Action<int, bool, string> requestPathCommit)
    {
        var config = ui.Config;
        var i18n = ui.Services.I18n;
        var lolPathStatus = config.General.LolPath.Count == 0
            ? i18n.T("settings.pathNotSet", "未配置")
            : i18n.T("settings.pathSetCount", "已设置 {count} 个路径").Replace("{count}", config.General.LolPath.Count.ToString());

        return SettingsCardKit.Expander(
            i18n.T("settings.lolPathGroup", "英雄联盟客户端路径"),
            i18n.T("settings.lolPathDesc", "设置英雄联盟客户端所在目录的路径"),
            config.General.LolPath.Count == 0 ? SettingsStatus.Unconfigured : SettingsStatus.Custom,
            headerControl: null,
            innerItems: LolPathItems(ui, pathEdit, requestPathCommit),
            headerIcon: SettingsCardKit.Glyph(Icons.Folder),
            statusText: lolPathStatus);
    }

    // 路径条目子卡片：普通条目 = 标题「客户端目录 N」+ 右侧输入框与删除按钮；WeGame 条目排在最前并附优先级说明。
    // 输入框值优先取编辑草稿（防抖期间的重渲染不能打断正在输入的文本）。
    // index 是 LolPath 中的真实索引（编辑/删除按它落位）；ordinal 是显示序号，仅用于无障碍标签编号。
    private static Element PathItemCard(
        SettingsUi ui,
        PathEditUi? pathEdit,
        Action<int, bool, string> requestPathCommit,
        int index,
        int ordinal,
        int clientOrdinal,
        string path)
    {
        var config = ui.Config;
        var i18n = ui.Services.I18n;
        var isWeGame = path == AppConfig.WeGameMarker;
        string textValue;
        if (pathEdit is { Index: var editIndex, IsWeGame: var editIsWeGame, Draft: var editDraft }
            && editIndex == index && editIsWeGame == isWeGame)
        {
            textValue = editDraft ?? string.Empty;
        }
        else
        {
            textValue = isWeGame ? config.General.WegamePath ?? string.Empty : path;
        }

        Element input = isWeGame
            ? TextBox(textValue, v => requestPathCommit(index, true, v), i18n.T("settings.wegameDirPlaceholder", "WeGame 安装目录"))
                .AutomationName("WeGame 路径")
            : TextBox(textValue, v => requestPathCommit(index, false, v), i18n.T("settings.clientDirPlaceholder", "英雄联盟客户端安装目录"))
                .AutomationName($"客户端路径 {ordinal}");

        var deleteButton = Button(
            Caption(Icons.Delete)
                .FontFamily(Icons.FontFamily)
                .Foreground(Theme.SecondaryText),
            () =>
            {
                // 删除 WeGame 条目时联动清空 WegamePath（对齐旧 handleRemovePath）
                var removed = config.General.LolPath[index];
                config.General.LolPath.RemoveAt(index);
                if (removed == AppConfig.WeGameMarker)
                {
                    config.General.WegamePath = null;
                }

                ui.Commit(nameof(GeneralConfig.LolPath));
            })
            .GhostButton()
            .CornerRadius(YuumiTheme.ControlRadius)
            .Width(32)
            .Height(32)
            .Padding(new Thickness(0))
            .AutomationName($"删除路径 {ordinal}")
            .ToolTip(i18n.T("settings.removePathTooltip", "删除此路径"))
            .VAlign(VerticalAlignment.Center);

        var header = isWeGame
            ? i18n.T("settings.wegameLaunchItem", "WeGame 启动项")
            : $"{i18n.T("settings.clientPathItem", "客户端目录")} {clientOrdinal}";
        string? description = isWeGame
            ? i18n.T("settings.wegameLaunchItemDesc", "优先通过 WeGame 启动客户端")
            : null;

        return SettingsCardKit.Card(
            header,
            description,
            HStack(8,
                input.Width(380).VAlign(VerticalAlignment.Center),
                deleteButton))
            .WithKey($"path-{index}-{path}");
    }

    private static Element[] LolPathItems(SettingsUi ui, PathEditUi? pathEdit, Action<int, bool, string> requestPathCommit)
    {
        var config = ui.Config;
        var i18n = ui.Services.I18n;
        var items = new List<Element>();

        if (config.General.LolPath.Count == 0)
        {
            items.Add(SettingsCardKit.Card(
                i18n.T("settings.pathEmpty", "暂无客户端路径"),
                i18n.T("settings.pathEmptyDesc", "可通过下方自动检测或浏览文件夹添加客户端目录"))
                .WithKey("path-empty"));
        }
        else
        {
            // WeGame 启动项固定显示在最前（与启动优先级一致），其余条目保持原顺序；
            // 行仍携带真实索引，编辑与删除落到正确条目。
            var orderedIndices = Enumerable.Range(0, config.General.LolPath.Count)
                .OrderByDescending(i => config.General.LolPath[i] == AppConfig.WeGameMarker);
            var ordinal = 0;
            var clientOrdinal = 0;
            foreach (var i in orderedIndices)
            {
                var path = config.General.LolPath[i];
                var currentClientOrdinal = path == AppConfig.WeGameMarker ? 0 : ++clientOrdinal;
                items.Add(PathItemCard(ui, pathEdit, requestPathCommit, i, ++ordinal, currentClientOrdinal, path));
            }
        }

        // 底部操作栏子卡片：自动检测 / 浏览文件夹 / 添加 WeGame 启动项
        items.Add(SettingsCardKit.Card(
            i18n.T("settings.lolPathManage", "添加路径"),
            i18n.T("settings.lolPathHint", "启动时将自动检测并提取客户端锁文件凭据；支持配置多个安装目录"),
            HStack(8,
                Button(i18n.T("settings.detectBtn", "自动检测"), async () =>
                {
                    var detected = await Task.Run(() => ui.Services.Services
                        .GetRequiredService<LolPathDetector>()
                        .DetectLolPath());
                    if (detected is null)
                    {
                        ui.Toast.Error(i18n.T("settings.lolNotRunning", "未检测到运行中的英雄联盟客户端"));
                        return;
                    }

                    if (config.General.LolPath.Contains(detected, StringComparer.Ordinal))
                    {
                        ui.Toast.Info(i18n.T("settings.pathAlreadyExists", "该路径已存在"));
                        return;
                    }

                    config.General.LolPath.Add(detected);
                    ui.Commit(nameof(GeneralConfig.LolPath));
                    ui.Toast.Success(i18n.T("settings.pathAdded", "已添加: {path}").Replace("{path}", detected));
                }).AutomationName("自动检测客户端路径"),
                Button(i18n.T("settings.browseBtn", "浏览文件夹"), async () =>
                {
                    var picked = await Services.FolderPickerService.PickFolderAsync();
                    if (picked is null)
                    {
                        return;
                    }

                    // 与路径列表其余条目同格式：正斜杠 + 盘符大写
                    var normalized = LolPathDetector.NormalizePath(picked);
                    if (config.General.LolPath.Contains(normalized, StringComparer.Ordinal))
                    {
                        ui.Toast.Info(i18n.T("settings.pathAlreadyExists", "该路径已存在"));
                        return;
                    }

                    config.General.LolPath.Add(normalized);
                    ui.Commit(nameof(GeneralConfig.LolPath));
                    ui.Toast.Success(i18n.T("settings.pathAdded", "已添加: {path}").Replace("{path}", normalized));
                }).AutomationName("浏览客户端文件夹"),
                Button(i18n.T("settings.wegameAddBtn", "添加 WeGame 启动项"), async () =>
                {
                    if (config.General.LolPath.Contains(AppConfig.WeGameMarker))
                    {
                        ui.Toast.Info(i18n.T("settings.wegameAlreadyExists", "WeGame 启动项已存在"));
                        return;
                    }

                    var detected = await Task.Run(() => ui.Services.Services
                        .GetRequiredService<LolPathDetector>()
                        .DetectWeGameDirectory());
                    if (detected is null)
                    {
                        ui.Toast.Error(i18n.T("settings.wegameNotInstalled", "未检测到 WeGame 安装路径，请先安装 WeGame"));
                        return;
                    }

                    config.General.LolPath.Add(AppConfig.WeGameMarker);
                    config.General.WegamePath = detected;
                    ui.Commit(nameof(GeneralConfig.LolPath));
                    ui.Toast.Success(i18n.T("settings.wegameAdded", "已添加 WeGame 启动项") + $" ({detected})");
                }).AutomationName("添加 WeGame 启动项")))
            .WithKey("path-actions"));

        return [.. items];
    }
}
