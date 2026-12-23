namespace Starter.Features.CustomCollections

open System.Collections
open System.Collections.Generic
open System.Collections.Specialized
open System.ComponentModel

#nowarn 3261 // Disable nullness warning

/// An observable list, that fires event only when requested
type ObservableList<'T>(capacity: int) =
    inherit List<'T>(capacity)

    let collectionChanged = Event<NotifyCollectionChangedEventHandler, NotifyCollectionChangedEventArgs>()
    let propertyChanged = Event<PropertyChangedEventHandler, PropertyChangedEventArgs>()

    interface INotifyCollectionChanged with
        [<CLIEvent>]
        member this.CollectionChanged = collectionChanged.Publish

    interface INotifyPropertyChanged with
        [<CLIEvent>]
        member this.PropertyChanged = propertyChanged.Publish

    member this.NotifyChanged() =
        collectionChanged.Trigger(this, NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset))
        propertyChanged.Trigger(this, PropertyChangedEventArgs(nameof this.Count))


/// Sorts lazily the list of tuples by the second value of the tuple.
type LazySorter<'a, 'b when 'b: comparison>(items: List<struct ('a * 'b)>) =
    let stack = Stack<struct (int * int)>()
    let mutable sorted = 0
    let mutable stopSort = false
    do if items.Count > 0 then stack.Push(struct (0, items.Count - 1))

    let swap a b =
        let temp = items[a]
        items[a] <- items[b]
        items[b] <- temp

    let partition lo hi =
        swap ((lo + hi) / 2) hi // Middle pivot (better than first on sorted data)
        let struct (_, pivot) = items[hi]
        let mutable store = lo
        for j in lo .. hi - 1 do
            let struct (_, x) = items[j]
            if x < pivot then // < because ascending
                swap j store
                store <- store + 1
        swap store hi
        store

    let insertionSort lo hi =
        for i in lo + 1 .. hi do
            let mutable j = i
            while j > lo &&
                  (let struct (_, k) = items[j]
                   let struct (_, k') = items[j-1]
                   k < k') do // < because ascending
                swap j (j - 1)
                j <- j - 1

    member _.Sorted = sorted

    /// Guarantees positions [0, n) are final.
    member _.EnsureSorted(n: int) =
        stopSort <- false
        while not stopSort && sorted < n && stack.Count > 0 do
            let struct (lo, hi) = stack.Pop()
            if lo > hi then ()
            elif lo = hi then sorted <- hi + 1
            elif hi - lo < 32 then
                insertionSort lo hi
                sorted <- hi + 1
            else
                let p = partition lo hi
                // push right, pivot, left -> left is processed first
                stack.Push(struct (p + 1, hi))
                stack.Push(struct (p, p))
                stack.Push(struct (lo, p - 1))

    member _.StopSort() = stopSort <- true

    member _.Reset() =
        stack.Clear()
        sorted <- 0
        if items.Count > 0 then stack.Push(struct (0, items.Count - 1))

type LazilySortedList<'a, 'b when 'a: not null and 'b: comparison>(capacity: int, weight: 'a -> 'b) =
    let items = List<struct ('a * 'b)>(capacity)
    let collectionChanged = Event<NotifyCollectionChangedEventHandler, NotifyCollectionChangedEventArgs>()
    let propertyChanged = Event<PropertyChangedEventHandler, PropertyChangedEventArgs>()

    let lazySorter = LazySorter<'a, 'b>(items)
    let get idx =
        lazySorter.EnsureSorted(idx + 30)
        let struct (e, _) = items[idx]
        e

    member this.AddRange(range: 'a seq) =
        lazySorter.StopSort()
        range
        |> Seq.map (fun e -> struct (e, weight e))
        |> items.AddRange
        lazySorter.Reset()

    member this.Count = items.Count

    interface INotifyCollectionChanged with
        [<CLIEvent>]
        member this.CollectionChanged = collectionChanged.Publish

    interface INotifyPropertyChanged with
        [<CLIEvent>]
        member this.PropertyChanged = propertyChanged.Publish

    member this.NotifyChanged() =
        collectionChanged.Trigger(null, NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset))
        propertyChanged.Trigger(null, PropertyChangedEventArgs(null))

    member this.Clear() =
        items.Clear()
        lazySorter.Reset()

    member this.ResetSort() = lazySorter.Reset()

    interface IList with
        member _.Count = items.Count
        member _.Item
            with get (i: int) : obj = get i
            and set _ _ = ()
        member _.IsReadOnly = true
        member _.IsFixedSize = true
        member _.IsSynchronized = false
        member _.SyncRoot = obj()
        member _.Contains _ = false
        member _.IndexOf _ = -1
        member _.Add _ = -1
        member _.Clear() = ()
        member _.Insert(_, _) = ()
        member _.Remove _ = ()
        member _.RemoveAt _ = ()
        member _.CopyTo(_, _) = ()
        member _.GetEnumerator() =
            (seq { for i in 0 .. items.Count - 1 -> box (get i) }).GetEnumerator() :> IEnumerator
