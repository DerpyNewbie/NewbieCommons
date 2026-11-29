using JetBrains.Annotations;
using UdonSharp;
using UnityEngine;

namespace DerpyNewbie.Common
{
    /// <summary>
    /// One per-frame source for behaviours that subscribe instead of defining <c>Update</c>, <c>FixedUpdate</c> or
    /// <c>PostLateUpdate</c> themselves. A subscriber receives <c>_Update</c>, <c>_FixedUpdate</c> or
    /// <c>_PostLateUpdate</c> every frame, or <c>_SlowUpdate</c>, <c>_SlowFixedUpdate</c> or
    /// <c>_SlowPostLateUpdate</c> one subscriber per frame in turn.
    /// </summary>
    /// <remarks>
    /// Subscribing twice is the same as once, unsubscribing something not subscribed does nothing, and both are safe
    /// from inside a callback: one unsubscribed during a pass leaves an empty slot that is packed after the pass, so no
    /// other subscriber misses its call or its slow turn, and one subscribed during a pass is first called in the next
    /// pass. Destroyed subscribers are skipped and dropped. Prefabs spawned at runtime can't have it injected; they find it with
    /// <see cref="Find"/> by its GameObject name, <see cref="ObjectName"/>.
    /// </remarks>
    [AddComponentMenu("Newbie Commons/Utils/UpdateManager")]
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    [DefaultExecutionOrder(-100000)]
    public class UpdateManager : UdonSharpBehaviour
    {
        /// <summary>The GameObject name <see cref="Find"/> looks for.</summary>
        public const string ObjectName = "UpdateManager";

        private const int InitialPoolSize = 256;

        private const int ListUpdate = 0;
        private const int ListSlowUpdate = 1;
        private const int ListFixedUpdate = 2;
        private const int ListSlowFixedUpdate = 3;
        private const int ListPostLateUpdate = 4;
        private const int ListSlowPostLateUpdate = 5;
        private const int ListCount = 6;

        private UdonSharpBehaviour[][] _lists;
        private int[] _counts;
        private int[] _slowIndices;
        private bool[] _hasHoles;

        /// <summary>The list a pass is calling, or -1: an unsubscribe from it only clears the slot.</summary>
        private int _runningList = -1;

        private bool _isInitialized;

        private void Start()
        {
            _EnsureInit();
        }

        #region EventSource

        private void Update()
        {
            if (!_isInitialized) return;
            Run(ListUpdate, "_Update");
            RunSlow(ListSlowUpdate, "_SlowUpdate");
        }

        private void FixedUpdate()
        {
            if (!_isInitialized) return;
            Run(ListFixedUpdate, "_FixedUpdate");
            RunSlow(ListSlowFixedUpdate, "_SlowFixedUpdate");
        }

        public override void PostLateUpdate()
        {
            if (!_isInitialized) return;
            Run(ListPostLateUpdate, "_PostLateUpdate");
            RunSlow(ListSlowPostLateUpdate, "_SlowPostLateUpdate");
        }

        #endregion

        #region Internals

        private void Run(int list, string eventName)
        {
            var count = _counts[list];
            if (count == 0) return;
            _runningList = list;
            // Only the ones subscribed when the pass began: one that unsubscribes and subscribes again in its callback
            // is added at the end, and would otherwise be called again in this pass, forever
            for (var i = 0; i < count; i++)
            {
                var b = _lists[list][i];
                if (b == null)
                {
                    // Unsubscribed during this pass, or destroyed without unsubscribing: a destroyed one is cleared so
                    // the pack drops it
                    _lists[list][i] = null;
                    _hasHoles[list] = true;
                    continue;
                }

                b.SendCustomEvent(eventName);
            }

            _runningList = -1;
            PackIfNeeded(list);
        }

        private void RunSlow(int list, string eventName)
        {
            var count = _counts[list];
            if (count == 0) return;
            // Goes round in turn, back to the start after the last or after the list shrank
            var index = _slowIndices[list] + 1;
            if (index >= count || index < 0) index = 0;
            _slowIndices[list] = index;
            var b = _lists[list][index];
            if (b == null)
            {
                _lists[list][index] = null;
                _hasHoles[list] = true;
                PackIfNeeded(list);
                return;
            }

            _runningList = list;
            b.SendCustomEvent(eventName);
            _runningList = -1;
            PackIfNeeded(list);
        }

        private void PackIfNeeded(int list)
        {
            if (!_hasHoles[list]) return;
            _hasHoles[list] = false;
            var items = _lists[list];
            var count = _counts[list];
            // Keeps a slow list's turn on the subscriber that was next: each slot emptied at or before the last one
            // called moves the turn back by one, as an unsubscribe outside a pass does
            var last = _slowIndices[list];
            var emptied = 0;
            for (var i = 0; i <= last && i < count; i++)
                if (items[i] == null)
                    emptied++;
            _slowIndices[list] = last - emptied;
            _counts[list] = items.RemoveNullsInPlace(count);
        }

        private void _EnsureInit()
        {
            if (_isInitialized) return;

            _lists = new UdonSharpBehaviour[ListCount][];
            _counts = new int[ListCount];
            _slowIndices = new int[ListCount];
            _hasHoles = new bool[ListCount];
            for (var i = 0; i < ListCount; i++)
            {
                _lists[i] = new UdonSharpBehaviour[InitialPoolSize];
                _slowIndices[i] = -1;
            }

            _isInitialized = true;
        }

        private void Subscribe(int list, UdonSharpBehaviour behaviour)
        {
            _EnsureInit();
            if (behaviour == null) return;
            var count = _counts[list];
            if (_lists[list].FindItem(behaviour, count) >= 0) return;

            _lists[list] = _lists[list].EnsureCapacity(count + 1, InitialPoolSize);
            _lists[list][count] = behaviour;
            _counts[list] = count + 1;
#if UNITY_EDITOR && NEWBIECOMMONS_UPDATER_VERBOSE
            Debug.Log($"[UpdateManager] list {list}: add {behaviour.name} at {count}");
#endif
        }

        private void Unsubscribe(int list, UdonSharpBehaviour behaviour)
        {
            _EnsureInit();
            if (behaviour == null) return;
            var index = _lists[list].FindItem(behaviour, _counts[list]);
            if (index < 0) return;
#if UNITY_EDITOR && NEWBIECOMMONS_UPDATER_VERBOSE
            Debug.Log($"[UpdateManager] list {list}: remove {behaviour.name} at {index}");
#endif

            if (_runningList == list)
            {
                _lists[list][index] = null;
                _hasHoles[list] = true;
                return;
            }

            _counts[list] = _lists[list].RemoveItemAtIndexInPlace(index, _counts[list]);
            // Keeps a slow list's turn on the subscriber that was next
            if (index <= _slowIndices[list]) _slowIndices[list]--;
        }

        private bool IsSubscribed(int list, UdonSharpBehaviour behaviour)
        {
            _EnsureInit();
            // A null would match an emptied slot
            if (behaviour == null) return false;
            return _lists[list].FindItem(behaviour, _counts[list]) >= 0;
        }

        #endregion

        #region PublicAPI

        /// <summary>Subscribes <paramref name="behaviour"/> to the <c>_Update</c> call. Subscribing twice is the same as once.</summary>
        [PublicAPI]
        public void SubscribeUpdate(UdonSharpBehaviour behaviour)
        {
            Subscribe(ListUpdate, behaviour);
        }

        /// <summary>Unsubscribes <paramref name="behaviour"/> from the <c>_Update</c> call, if subscribed.</summary>
        [PublicAPI]
        public void UnsubscribeUpdate(UdonSharpBehaviour behaviour)
        {
            Unsubscribe(ListUpdate, behaviour);
        }

        /// <summary>
        /// Subscribes <paramref name="behaviour"/> to the <c>_SlowUpdate</c> call: one subscriber per <c>Update</c>, in
        /// turn, so <see cref="Time.deltaTime"/> is not the time since its last call.
        /// </summary>
        [PublicAPI]
        public void SubscribeSlowUpdate(UdonSharpBehaviour behaviour)
        {
            Subscribe(ListSlowUpdate, behaviour);
        }

        /// <summary>Unsubscribes <paramref name="behaviour"/> from the <c>_SlowUpdate</c> call, if subscribed.</summary>
        [PublicAPI]
        public void UnsubscribeSlowUpdate(UdonSharpBehaviour behaviour)
        {
            Unsubscribe(ListSlowUpdate, behaviour);
        }

        /// <summary>Subscribes <paramref name="behaviour"/> to the <c>_PostLateUpdate</c> call. Subscribing twice is the same as once.</summary>
        [PublicAPI]
        public void SubscribePostLateUpdate(UdonSharpBehaviour behaviour)
        {
            Subscribe(ListPostLateUpdate, behaviour);
        }

        /// <summary>Unsubscribes <paramref name="behaviour"/> from the <c>_PostLateUpdate</c> call, if subscribed.</summary>
        [PublicAPI]
        public void UnsubscribePostLateUpdate(UdonSharpBehaviour behaviour)
        {
            Unsubscribe(ListPostLateUpdate, behaviour);
        }

        /// <summary>
        /// Subscribes <paramref name="behaviour"/> to the <c>_SlowPostLateUpdate</c> call: one subscriber per
        /// <c>PostLateUpdate</c>, in turn, so <see cref="Time.deltaTime"/> is not the time since its last call.
        /// </summary>
        [PublicAPI]
        public void SubscribeSlowPostLateUpdate(UdonSharpBehaviour behaviour)
        {
            Subscribe(ListSlowPostLateUpdate, behaviour);
        }

        /// <summary>Unsubscribes <paramref name="behaviour"/> from the <c>_SlowPostLateUpdate</c> call, if subscribed.</summary>
        [PublicAPI]
        public void UnsubscribeSlowPostLateUpdate(UdonSharpBehaviour behaviour)
        {
            Unsubscribe(ListSlowPostLateUpdate, behaviour);
        }

        /// <summary>The same as <see cref="UnsubscribeSlowPostLateUpdate"/>; kept for existing callers.</summary>
        [PublicAPI]
        public void UnsubscribeSlowLateUpdate(UdonSharpBehaviour behaviour)
        {
            Unsubscribe(ListSlowPostLateUpdate, behaviour);
        }

        /// <summary>Subscribes <paramref name="behaviour"/> to the <c>_FixedUpdate</c> call. Subscribing twice is the same as once.</summary>
        [PublicAPI]
        public void SubscribeFixedUpdate(UdonSharpBehaviour behaviour)
        {
            Subscribe(ListFixedUpdate, behaviour);
        }

        /// <summary>Unsubscribes <paramref name="behaviour"/> from the <c>_FixedUpdate</c> call, if subscribed.</summary>
        [PublicAPI]
        public void UnsubscribeFixedUpdate(UdonSharpBehaviour behaviour)
        {
            Unsubscribe(ListFixedUpdate, behaviour);
        }

        /// <summary>
        /// Subscribes <paramref name="behaviour"/> to the <c>_SlowFixedUpdate</c> call: one subscriber per
        /// <c>FixedUpdate</c>, in turn.
        /// </summary>
        [PublicAPI]
        public void SubscribeSlowFixedUpdate(UdonSharpBehaviour behaviour)
        {
            Subscribe(ListSlowFixedUpdate, behaviour);
        }

        /// <summary>Unsubscribes <paramref name="behaviour"/> from the <c>_SlowFixedUpdate</c> call, if subscribed.</summary>
        [PublicAPI]
        public void UnsubscribeSlowFixedUpdate(UdonSharpBehaviour behaviour)
        {
            Unsubscribe(ListSlowFixedUpdate, behaviour);
        }

        /// <summary>Whether <paramref name="behaviour"/> is subscribed to the <c>_Update</c> call.</summary>
        [PublicAPI]
        public bool IsSubscribedUpdate(UdonSharpBehaviour behaviour)
        {
            return IsSubscribed(ListUpdate, behaviour);
        }

        /// <summary>Whether <paramref name="behaviour"/> is subscribed to the <c>_PostLateUpdate</c> call.</summary>
        [PublicAPI]
        public bool IsSubscribedPostLateUpdate(UdonSharpBehaviour behaviour)
        {
            return IsSubscribed(ListPostLateUpdate, behaviour);
        }

        /// <summary>Whether <paramref name="behaviour"/> is subscribed to the <c>_FixedUpdate</c> call.</summary>
        [PublicAPI]
        public bool IsSubscribedFixedUpdate(UdonSharpBehaviour behaviour)
        {
            return IsSubscribed(ListFixedUpdate, behaviour);
        }

        /// <summary>The scene's update manager, found by its GameObject name (<see cref="ObjectName"/>), or null.</summary>
        [PublicAPI] [CanBeNull]
        public static UpdateManager Find()
        {
            var go = GameObject.Find(ObjectName);
            return go != null ? go.GetComponent<UpdateManager>() : null;
        }

        #endregion
    }
}
