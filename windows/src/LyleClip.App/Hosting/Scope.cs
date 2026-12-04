namespace LyleClip.App.Hosting;

/// <summary>释放时执行一次指定的动作,把"先暂停某件事,之后再恢复"写成 using 作用域,恢复动作不会被漏掉也不会执行两次。</summary>
internal sealed class Scope(Action onDispose) : IDisposable
{
    private Action? _onDispose = onDispose;

    public void Dispose()
    {
        _onDispose?.Invoke();
        _onDispose = null;
    }
}
