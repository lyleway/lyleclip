// 界面测试共用同一个应用实例与界面线程,窗口、剪贴板与全局热键又是进程级的共享资源,测试必须逐个运行
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]
