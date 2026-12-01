using System.Windows;

namespace SvnManager.App.Services;

/// <summary>
/// 应用 .NET Fluent 主题模式。控件若使用 <c>DynamicResource</c> 引用主题画刷，
/// 运行中切换会立即生效，无需重启。
/// </summary>
public static class ThemeManager
{
    public static void Apply(bool nightMode)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        // ThemeMode 在 .NET 10 仍标记为实验性 API（WPF0001），这里集中屏蔽。
#pragma warning disable WPF0001
        app.ThemeMode = nightMode ? ThemeMode.Dark : ThemeMode.Light;
#pragma warning restore WPF0001
    }
}
