using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace KOTU.Core.Collections;

/// <summary>빈 탐색 화면만 한 번에 채운다. 기존 파일 행은 일반적인 변경 통지로 갱신한다.</summary>
public sealed class InitialBatchCollection<T> : ObservableCollection<T> where T : class
{
    internal const int Threshold = 128;

    internal void FillInitial(IReadOnlyList<T> values, T? leading = null)
    {
        CheckReentrancy();
        if (Count != 0 && (Count != 1 || leading is null || !ReferenceEquals(Items[0], leading)))
            throw new InvalidOperationException("Initial fill cannot replace existing items.");

        // WinUI는 여러 항목의 Add 이벤트를 지원하지 않는다. 완성된 순서만 한 번 공개한다.
        if (leading is not null && Count == 0) Items.Add(leading);
        if (Items is List<T> list) list.AddRange(values);
        else foreach (var value in values) Items.Add(value);
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
