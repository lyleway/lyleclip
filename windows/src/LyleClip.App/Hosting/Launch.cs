using LyleClip.Core;
using LyleClip.Core.Settings;
using LyleClip.Platform.Shell;

namespace LyleClip.App.Hosting;

/// <summary>进程启动时就确定下来的东西:谁是唯一实例、数据放在哪、设置是什么、启动时要不要顺带执行一个命令。</summary>
internal sealed record Launch(SingleInstance Instance, AppPaths Paths, SettingsStore Settings, AppCommand? Command);
