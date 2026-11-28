using DerpyNewbie.Common;
using NUnit.Framework;
using UdonSharp;
using UnityEngine;

namespace DerpyNewbie.Tests.Common
{
    /// <summary>The list rules <see cref="UpdateManager"/> keeps through <see cref="UpdateListLogic"/>.</summary>
    public class UpdateManagerTest
    {
        private GameObject _root;
        private UdonSharpBehaviour _a, _b, _c;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("UpdateManagerTest");
            // Any behaviour works as a subscriber: only its identity matters here
            _a = new GameObject("A").AddComponent<UpdateManager>();
            _b = new GameObject("B").AddComponent<UpdateManager>();
            _c = new GameObject("C").AddComponent<UpdateManager>();
            _a.transform.SetParent(_root.transform);
            _b.transform.SetParent(_root.transform);
            _c.transform.SetParent(_root.transform);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void IndexOfOnlySearchesLiveSlots()
        {
            var items = new[] { _a, _b, _b };
            Assert.AreEqual(1, UpdateListLogic.IndexOf(items, 2, _b));
            Assert.AreEqual(-1, UpdateListLogic.IndexOf(items, 1, _b), "a copy past the count isn't a subscriber");
            Assert.AreEqual(-1, UpdateListLogic.IndexOf(items, 2, null));
        }

        [Test]
        public void RemoveAtKeepsOrderAndClearsTheFreedSlot()
        {
            var items = new[] { _a, _b, _c };
            var count = UpdateListLogic.RemoveAt(items, 3, 0);
            Assert.AreEqual(2, count);
            Assert.AreSame(_b, items[0]);
            Assert.AreSame(_c, items[1]);
            Assert.IsNull(items[2]);
        }

        [Test]
        public void RemovingTheSameOneTwiceNeverLowersTheCountTwice()
        {
            // The old manager shifted without clearing the tail, so a second removal of the last one found its stale
            // copy and took the count below zero
            var items = new UdonSharpBehaviour[] { _a, _b, null };
            var count = 2;
            for (var i = 0; i < 2; i++)
            {
                var index = UpdateListLogic.IndexOf(items, count, _b);
                if (index >= 0) count = UpdateListLogic.RemoveAt(items, count, index);
            }

            Assert.AreEqual(1, count);
            Assert.AreSame(_a, items[0]);
        }

        [Test]
        public void PackDropsEmptySlotsInOrder()
        {
            var items = new[] { null, _a, null, _b, _c };
            var count = UpdateListLogic.Pack(items, 4);
            Assert.AreEqual(2, count);
            Assert.AreSame(_a, items[0]);
            Assert.AreSame(_b, items[1]);
            Assert.IsNull(items[2]);
            Assert.IsNull(items[3]);
            Assert.AreSame(_c, items[4], "slots past the count are left alone");
        }

        [Test]
        public void EnsureCapacityGrowsAndKeepsTheItems()
        {
            var items = new[] { _a, _b };
            Assert.AreSame(items, UpdateListLogic.EnsureCapacity(items, 2, 4));
            var grown = UpdateListLogic.EnsureCapacity(items, 3, 4);
            Assert.AreEqual(6, grown.Length);
            Assert.AreSame(_a, grown[0]);
            Assert.AreSame(_b, grown[1]);
            Assert.AreEqual(10, UpdateListLogic.EnsureCapacity(items, 10, 4).Length, "at least what's needed");
        }

        [Test]
        public void SlowIndexGoesRoundInTurn()
        {
            Assert.AreEqual(0, UpdateListLogic.NextSlowIndex(-1, 3));
            Assert.AreEqual(1, UpdateListLogic.NextSlowIndex(0, 3));
            Assert.AreEqual(0, UpdateListLogic.NextSlowIndex(2, 3));
            Assert.AreEqual(0, UpdateListLogic.NextSlowIndex(5, 3), "after the list shrank");
            Assert.AreEqual(0, UpdateListLogic.NextSlowIndex(0, 0));
        }
    }
}
