using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LyleClip.Presentation;

/// <summary>界面绑定用的基类:属性变化时通知界面刷新。只在界面线程使用。</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Raise([CallerMemberName] string? property = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));

    /// <summary>值确有变化才赋值并通知,返回是否变化。</summary>
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(property);
        return true;
    }
}
