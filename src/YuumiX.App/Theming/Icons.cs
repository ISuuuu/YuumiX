namespace YuumiX.App.Theming;

/// <summary>
/// 字形与字体族集中表（R11 / AGENTS §5.14）：<c>\uE...</c> 字形字面量与图标字体族字符串
/// 只允许出现在本类，页面/控件一律引用这里的语义常量。
/// </summary>
public static class Icons
{
    /// <summary>
    /// 图标字体族。Win10 未随系统安装 Segoe Fluent Icons，只写前者会渲染成方框，
    /// 因此必须带 Segoe MDL2 Assets 回退（本串是唯一出处，禁止再写字面量）。
    /// </summary>
    public const string FontFamily = "Segoe Fluent Icons, Segoe MDL2 Assets";

    /// <summary>
    /// 等宽字体族。WinUI 无 CSS 式字体回退链：CSS 关键字不是合法字体名（静默丢弃），
    /// SF Mono 也不存在于 Windows，一律走 Cascadia Mono → Consolas。
    /// </summary>
    public const string MonoFontFamily = "Cascadia Mono, Consolas";

    // —— 侧边栏导航（沿用本项目既有字形，RouteCatalog / SidebarAction 共用）——

    /// <summary>主页。</summary>
    public const string Home = "\uE80F";

    /// <summary>生涯。</summary>
    public const string Career = "\uE81E";

    /// <summary>战绩查询。</summary>
    public const string Search = "\uE721";

    /// <summary>对局信息。</summary>
    public const string GameInfo = "\uE7FC";

    /// <summary>云顶之弈。</summary>
    public const string Tft = "\uE8B4";

    /// <summary>人群：路人集入口 / 对局信息「按队伍」视图。</summary>
    public const string People = "\uE716";

    /// <summary>工具箱。</summary>
    public const string Tools = "\uE90F";

    /// <summary>设置。</summary>
    public const string Settings = "\uE713";

    /// <summary>OP.GG 独立窗口入口。</summary>
    public const string Opgg = "\uE737";

    /// <summary>循环箭头：「修复无限加载」动作项。</summary>
    public const string Refresh = "\uE72C";

    /// <summary>消息：公告入口 / 公告弹窗标题。用 E8BD（Message）而非 E7E7：
    /// E7E7 是实心墨块字形，与侧边栏/弹窗里其余细线描边风格的 Segoe 字形观感不一致。</summary>
    public const string Notice = "\uE8BD";

    // —— 通用状态 ——

    /// <summary>对勾：成功 / 空态占位。</summary>
    public const string CheckMark = "\uE73E";

    /// <summary>错误：加载失败 / 败方 / 下载失败。</summary>
    public const string Error = "\uE783";

    /// <summary>警告：离线横幅 / 风险提示。</summary>
    public const string Warning = "\uE7BA";

    /// <summary>取消：关闭按钮 / 不可用状态。</summary>
    public const string Cancel = "\uE711";

    // —— 操作 ——

    /// <summary>播放：观看回放。</summary>
    public const string Play = "\uE768";

    /// <summary>回放：回放入口默认态。</summary>
    public const string Replay = "\uE896";

    /// <summary>左箭头：上一个。</summary>
    public const string ChevronLeft = "\uE76B";

    /// <summary>右箭头：下一个 / 收起。</summary>
    public const string ChevronRight = "\uE76C";

    /// <summary>下箭头：展开。</summary>
    public const string ChevronDown = "\uE70D";

    /// <summary>复制：对局 ID / 资料卡复制按钮。</summary>
    public const string Copy = "\uE8C8";

    /// <summary>锁（E72E 在 Segoe MDL2 / Fluent 里是 Lock，不是眼睛）：对局记录私密 / 战绩已隐藏提示。</summary>
    public const string View = "\uE72E";

    /// <summary>人形占位：无头像时的兜底图形。</summary>
    public const string PersonPlaceholder = "\uE77B";

    /// <summary>列表：「全部战绩」视图切换。</summary>
    public const string AllMatches = "\uE80A";

    /// <summary>图钉（未置顶）：窗口置顶按钮。</summary>
    public const string Pin = "\uE718";

    /// <summary>图钉（已置顶）：窗口已置顶状态。</summary>
    public const string Pinned = "\uE840";

    // —— 设置页卡片图标（Segoe MDL2 Assets / Fluent Icons 共有字形，确保 Win10/Win11 均不方框）——

    /// <summary>文件夹：客户端路径 / 日志文件。</summary>
    public const string Folder = "\uE8B7";

    /// <summary>云朵：云端服务。</summary>
    public const string Cloud = "\uE753";

    /// <summary>底部停靠（DockBottom）：关闭到托盘。</summary>
    public const string Minimize = "\uE90E";

    /// <summary>缩回窗口：启动时最小化。</summary>
    public const string BackToWindow = "\uE73F";

    /// <summary>删除：清除缓存。</summary>
    public const string Delete = "\uE74D";

    /// <summary>同步：软件更新。</summary>
    public const string Sync = "\uE895";

    /// <summary>亮度：Mica 背景。</summary>
    public const string Brightness = "\uE706";

    /// <summary>调色板：主题模式 / 配色设置。</summary>
    public const string ColorPalette = "\uE790";

    /// <summary>缩放：界面缩放。</summary>
    public const string Zoom = "\uE71E";

    /// <summary>地球：语言设置 / HTTP 代理。</summary>
    public const string Globe = "\uE774";

    /// <summary>诊断：LCU API 并发数。</summary>
    public const string Diagnostic = "\uE9D9";

    /// <summary>历史记录：默认对局数量。</summary>
    public const string History = "\uE81C";

    /// <summary>筛选：对局信息过滤。</summary>
    public const string Filter = "\uE71C";

    /// <summary>保存：保留对局信息界面内容。</summary>
    public const string Save = "\uE74E";

    /// <summary>星标：对局详情中显示段位。</summary>
    public const string FavoriteStar = "\uE734";

    /// <summary>弹出窗口：自动显示 OP.GG / 选人页面主动弹出。</summary>
    public const string OpenInNewWindow = "\uE8A7";

    /// <summary>键盘：全局显隐热键。</summary>
    public const string Keyboard = "\uE765";

    /// <summary>列表：隐藏菜单。</summary>
    public const string BulletedList = "\uE8FD";

    /// <summary>相机：多杀自动截图。</summary>
    public const string Camera = "\uE722";

    /// <summary>文档：日志等级。</summary>
    public const string Document = "\uE8A5";

    /// <summary>信息：关于 YuumiX。</summary>
    public const string Info = "\uE946";

    // —— 工具页卡片图标（Segoe MDL2 Assets / Fluent Icons 共有字形，确保 Win10/Win11 均不方框）——

    /// <summary>切换箭头：自动接受交换请求。</summary>
    public const string Switch = "\uE8AB";

    /// <summary>闪电：自动设置召唤师技能。</summary>
    public const string Lightning = "\uE945";

    /// <summary>眼睛：观战。</summary>
    public const string Eye = "\uE7B3";

    /// <summary>加号：自动创建大厅。</summary>
    public const string Add = "\uE710";

    /// <summary>锁：游戏设置锁定（与 <see cref="View"/> 同用 E72E，作为独立语义别名保留）。</summary>
    public const string Lock = "\uE72E";

    /// <summary>电源：快速重启客户端。</summary>
    public const string Power = "\uE7E8";

    /// <summary>编辑：个性签名。</summary>
    public const string Edit = "\uE70F";

    /// <summary>图片：生涯背景。</summary>
    public const string Picture = "\uE8B9";

    /// <summary>标签：段位伪装。</summary>
    public const string Tag = "\uE8EC";

    /// <summary>盾牌：自动禁用英雄。</summary>
    public const string Shield = "\uEA18";

    // —— 战利品与熟练度 ——

    /// <summary>包裹/宝箱：战利品材料与英雄宝箱。</summary>
    public const string Package = "\uE7B8";

    /// <summary>钥匙：战利品钥匙。</summary>
    public const string Key = "\uE8D7";

    /// <summary>收藏库：碎片库存管理。</summary>
    public const string Library = "\uE8F1";
}
