using System.Collections;
using LyleClip.Presentation;

namespace LyleClip.App.Preview;

/// <summary>
/// 让 <see cref="PreviewText"/> 能作为列表控件的数据源。控件靠 <see cref="IList"/> 的下标访问做虚拟化:
/// 只取看得见的段落,2 MB 的文本不会被整个枚举一遍。段落是只读的,取用时才生成。
/// </summary>
internal sealed class ParagraphList(PreviewText text) : IList
{
    public PreviewText Text { get; } = text;

    public int Count => Text.Count;

    public bool IsReadOnly => true;

    public bool IsFixedSize => true;

    public bool IsSynchronized => false;

    public object SyncRoot => this;

    public object? this[int index]
    {
        get => Text[index];
        set => throw new NotSupportedException();
    }

    public IEnumerator GetEnumerator() => Text.GetEnumerator();

    /// <summary>段落每次取用都是新生成的,按内容找位置没有意义;只读的列表也没有人会按内容去找。</summary>
    public int IndexOf(object? value) => -1;

    public bool Contains(object? value) => false;

    public int Add(object? value) => throw new NotSupportedException();

    public void Insert(int index, object? value) => throw new NotSupportedException();

    public void Remove(object? value) => throw new NotSupportedException();

    public void RemoveAt(int index) => throw new NotSupportedException();

    public void Clear() => throw new NotSupportedException();

    public void CopyTo(Array array, int index) => throw new NotSupportedException();
}
