using System;
using JetBrains.Annotations;

namespace DerpyNewbie.Common
{
    public static class ArrayUtils
    {
        [PublicAPI] [Pure]
        public static T[] AddAsList<T>(this T[] arr, T item)
        {
            var newArr = new T[arr.Length + 1];
            Array.Copy(arr, newArr, arr.Length);
            newArr[arr.Length] = item;
            return newArr;
        }

        [PublicAPI] [Pure]
        public static T[] AddAsSet<T>(this T[] arr, T item)
        {
            return arr.ContainsItem(item) ? arr : arr.AddAsList(item);
        }

        [PublicAPI] [Pure]
        public static T[] InsertItemAtIndex<T>(this T[] arr, int index, T item)
        {
            bool _;
            return arr.InsertItemAtIndex(index, item, out _);
        }

        [PublicAPI] [Pure]
        public static T[] InsertItemAtIndex<T>(this T[] arr, int index, T item, out bool result)
        {
            if (index < 0 || index > arr.Length)
            {
                result = false;
                return arr;
            }

            var newArr = new T[arr.Length + 1];
            if (arr.Length != 0)
            {
                Array.Copy(arr, newArr, index);
                if (arr.Length - index != 0)
                    Array.ConstrainedCopy(arr, index, newArr, index + 1, arr.Length - index);
            }

            newArr[index] = item;

            result = true;
            return newArr;
        }

        [PublicAPI] [Pure]
        public static T[] RemoveItem<T>(this T[] arr, T item)
        {
            bool _;
            return arr.RemoveItem(item, out _);
        }

        [PublicAPI] [Pure]
        public static T[] RemoveItem<T>(this T[] arr, T item, out bool result)
        {
            var itemIndex = arr.FindItem(item);
            return arr.RemoveItemAtIndex(itemIndex, out result);
        }

        [PublicAPI] [Pure]
        public static T[] RemoveItemAtIndex<T>(this T[] arr, int index)
        {
            bool _;
            return arr.RemoveItemAtIndex(index, out _);
        }

        [PublicAPI] [Pure]
        public static T[] RemoveItemAtIndex<T>(this T[] arr, int index, out bool result)
        {
            if (index < 0 || index >= arr.Length)
            {
                result = false;
                return arr;
            }

            var isLastItem = index == arr.Length - 1;
            var newArr = new T[arr.Length - 1];

            Array.Copy(arr, newArr, newArr.Length);
            if (!isLastItem)
                Array.ConstrainedCopy(arr, index + 1, newArr, index, arr.Length - (index + 1));

            result = true;
            return newArr;
        }

        [PublicAPI] [Pure]
        public static bool ContainsItem<T>(this T[] arr, T item)
        {
            return arr.FindItem(item) != -1;
        }

        [PublicAPI] [Pure]
        public static bool ContainsString(this string[] arr, string item,
            StringComparison comparison = StringComparison.Ordinal)
        {
            return arr.FindString(item, comparison) != -1;
        }

        [PublicAPI] [Pure]
        public static int FindString(this string[] arr, string item,
            StringComparison comparison = StringComparison.Ordinal)
        {
            if (item == null)
            {
                for (var i = 0; i < arr.Length; i++)
                    if (arr[i] == null)
                        return i;
                return -1;
            }

            for (var i = 0; i < arr.Length; i++)
                if (arr[i] != null && arr[i].Equals(item, comparison))
                    return i;
            return -1;
        }

        [PublicAPI] [Pure]
        public static int FindItem<T>(this T[] arr, T item)
        {
            if (item == null)
            {
                for (var i = 0; i < arr.Length; i++)
                    if (arr[i] == null)
                        return i;
                return -1;
            }

            for (var i = 0; i < arr.Length; i++)
                if (arr[i] != null && arr[i].Equals(item))
                    return i;
            return -1;
        }

        [PublicAPI] [Pure]
        public static T[] AppendArray<T>(this T[] lhs, T[] rhs)
        {
            var r = new T[lhs.Length + rhs.Length];
            Array.ConstrainedCopy(lhs, 0, r, 0, lhs.Length);
            Array.ConstrainedCopy(rhs, 0, r, lhs.Length, rhs.Length);
            return r;
        }

        [PublicAPI] [Pure]
        public static T[] GetSpanOfArray<T>(this T[] arr, int index, int length)
        {
            if (arr == null || arr.Length < index + length) return null;

            var r = new T[length];
            Array.ConstrainedCopy(arr, index, r, 0, length);
            return r;
        }

        [PublicAPI] [Pure]
        public static T[] SwapItem<T>(this T[] arr, int src, int dst)
        {
            (arr[dst], arr[src]) = (arr[src], arr[dst]);
            return arr;
        }

        #region Counted arrays

        // A counted array is used like a list: only its first `count` slots are live, and the slots past the count are
        // kept cleared so a search never finds a stale copy there. These don't allocate unless the array must grow.

        /// <summary>
        /// Index of <paramref name="item"/> among the first <paramref name="count"/> slots of <paramref name="arr"/>,
        /// or -1.
        /// </summary>
        [PublicAPI] [Pure]
        public static int FindItem<T>(this T[] arr, T item, int count)
        {
            if (arr == null) return -1;
            if (count > arr.Length) count = arr.Length;
            if (item == null)
            {
                for (var i = 0; i < count; i++)
                    if (arr[i] == null)
                        return i;
                return -1;
            }

            for (var i = 0; i < count; i++)
                if (arr[i] != null && arr[i].Equals(item))
                    return i;
            return -1;
        }

        /// <summary>
        /// <paramref name="arr"/> if it has at least <paramref name="capacity"/> slots, else a copy of it that is
        /// <paramref name="growBy"/> slots longer, or <paramref name="capacity"/> long if that is more.
        /// </summary>
        [PublicAPI] [Pure]
        public static T[] EnsureCapacity<T>(this T[] arr, int capacity, int growBy)
        {
            var length = arr == null ? 0 : arr.Length;
            if (length >= capacity) return arr;
            var size = length + growBy;
            if (size < capacity) size = capacity;
            var grown = new T[size];
            if (length != 0) Array.Copy(arr, grown, length);
            return grown;
        }

        /// <summary>
        /// Removes slot <paramref name="index"/> of the first <paramref name="count"/>, keeping the order, and clears
        /// the freed slot.
        /// </summary>
        /// <returns>The new count: <paramref name="count"/> if <paramref name="index"/> is out of range.</returns>
        [PublicAPI]
        public static int RemoveItemAtIndexInPlace<T>(this T[] arr, int index, int count)
        {
            if (index < 0 || index >= count) return count;
            var tail = count - index - 1;
            if (tail > 0) Array.Copy(arr, index + 1, arr, index, tail);
            Array.Clear(arr, count - 1, 1);
            return count - 1;
        }

        /// <summary>
        /// Drops the null slots among the first <paramref name="count"/>, keeping the order, and clears the freed
        /// slots. Slots past <paramref name="count"/> are left as they are.
        /// </summary>
        /// <returns>The new count.</returns>
        [PublicAPI]
        public static int RemoveNullsInPlace<T>(this T[] arr, int count)
        {
            var write = 0;
            for (var read = 0; read < count; read++)
            {
                var item = arr[read];
                if (item == null) continue;
                arr[write] = item;
                write++;
            }

            if (write < count) Array.Clear(arr, write, count - write);
            return write;
        }

        #endregion
    }
}