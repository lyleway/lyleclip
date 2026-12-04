// 全局热键、剪贴板与前台窗口都是进程级的共享资源,测试必须逐个运行
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]
