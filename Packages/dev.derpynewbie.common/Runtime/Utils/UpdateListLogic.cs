using JetBrains.Annotations;
using UdonSharp;

namespace DerpyNewbie.Common
{
    /// <summary>
    /// The list operations of <see cref="UpdateManager"/>: each list is an array whose first <c>count</c> slots are live.
    /// Slots past the count are always cleared, so a search never finds a stale copy there.
    /// </summary>
    public static class UpdateListLogic
    {
        /// <summary>Index of <paramref name="item"/> among the first <paramref name="count"/> slots, or -1.</summary>
        [Pure]
        public static int IndexOf(UdonSharpBehaviour[] items, int count, UdonSharpBehaviour item)
        {
            if (items == null || item == null) return -1;
            for (var i = 0; i < count; i++)
                if (items[i] == item)
                    return i;
            return -1;
        }

        /// <summary>
        /// <paramref name="items"/> if it holds <paramref name="needed"/> slots, else a copy that is
        /// <paramref name="growBy"/> slots longer (enough for <paramref name="needed"/>).
        /// </summary>
        public static UdonSharpBehaviour[] EnsureCapacity(UdonSharpBehaviour[] items, int needed, int growBy)
        {
            var length = items == null ? 0 : items.Length;
            if (length >= needed) return items;
            var size = length + growBy;
            if (size < needed) size = needed;
            var grown = new UdonSharpBehaviour[size];
            if (items != null) System.Array.Copy(items, grown, length);
            return grown;
        }

        /// <summary>Removes slot <paramref name="index"/>, keeping the order; returns the new count.</summary>
        public static int RemoveAt(UdonSharpBehaviour[] items, int count, int index)
        {
            if (index < 0 || index >= count) return count;
            var tail = count - index - 1;
            if (tail > 0) System.Array.Copy(items, index + 1, items, index, tail);
            items[count - 1] = null;
            return count - 1;
        }

        /// <summary>Drops the empty slots among the first <paramref name="count"/>, keeping the order; returns the new count.</summary>
        public static int Pack(UdonSharpBehaviour[] items, int count)
        {
            var write = 0;
            for (var read = 0; read < count; read++)
            {
                var item = items[read];
                if (item == null) continue;
                items[write] = item;
                write++;
            }

            for (var i = write; i < count; i++) items[i] = null;
            return write;
        }

        /// <summary>The next slot a one-per-frame (slow) list calls after <paramref name="last"/>, wrapping round.</summary>
        [Pure]
        public static int NextSlowIndex(int last, int count)
        {
            if (count <= 0) return 0;
            var next = last + 1;
            return next >= count || next < 0 ? 0 : next;
        }
    }
}
