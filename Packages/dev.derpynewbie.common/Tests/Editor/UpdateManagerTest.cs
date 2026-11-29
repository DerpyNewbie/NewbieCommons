using System.Collections.Generic;
using System.Reflection;
using DerpyNewbie.Common;
using NUnit.Framework;
using UnityEngine;

namespace DerpyNewbie.Tests.Common
{
    /// <summary>How <see cref="UpdateManager"/> calls its subscribers when they subscribe or unsubscribe in a callback.</summary>
    public class UpdateManagerTest
    {
        private static readonly MethodInfo UpdateMethod =
            typeof(UpdateManager).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject _root;
        private UpdateManager _manager;
        private List<string> _calls;
        private UpdateManagerTestSubscriber _a, _b, _c;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("UpdateManagerTest");
            _manager = _root.AddComponent<UpdateManager>();
            _calls = new List<string>();
            _a = CreateSubscriber("A");
            _b = CreateSubscriber("B");
            _c = CreateSubscriber("C");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
        }

        private UpdateManagerTestSubscriber CreateSubscriber(string subscriberName)
        {
            var go = new GameObject(subscriberName);
            go.transform.SetParent(_root.transform);
            var subscriber = go.AddComponent<UpdateManagerTestSubscriber>();
            subscriber.manager = _manager;
            subscriber.calls = _calls;
            return subscriber;
        }

        private void RunUpdate()
        {
            UpdateMethod.Invoke(_manager, null);
        }

        [Test]
        public void SubscribingTwiceCallsOnce()
        {
            _manager.SubscribeUpdate(_a);
            _manager.SubscribeUpdate(_a);
            RunUpdate();
            Assert.That(_a.updateCount, Is.EqualTo(1));
        }

        [Test]
        public void ResubscribingInACallbackIsCalledOncePerPass()
        {
            _a.resubscribeOnUpdate = true;
            _manager.SubscribeUpdate(_a);
            _manager.SubscribeUpdate(_b);

            RunUpdate();
            Assert.That(_a.updateCount, Is.EqualTo(1));
            Assert.That(_b.updateCount, Is.EqualTo(1));

            RunUpdate();
            Assert.That(_a.updateCount, Is.EqualTo(2));
            Assert.That(_b.updateCount, Is.EqualTo(2));
            Assert.That(_manager.IsSubscribedUpdate(_a), Is.True);
        }

        [Test]
        public void SubscribedInACallbackIsFirstCalledInTheNextPass()
        {
            _a.subscribeOnUpdate = _b;
            _manager.SubscribeUpdate(_a);

            RunUpdate();
            Assert.That(_b.updateCount, Is.Zero);

            RunUpdate();
            Assert.That(_b.updateCount, Is.EqualTo(1));
        }

        [Test]
        public void UnsubscribingInACallbackSkipsNoOne()
        {
            _a.unsubscribeOnUpdate = true;
            _manager.SubscribeUpdate(_a);
            _manager.SubscribeUpdate(_b);
            _manager.SubscribeUpdate(_c);

            RunUpdate();
            Assert.That(_calls, Is.EqualTo(new[] { "A", "B", "C" }));
            Assert.That(_manager.IsSubscribedUpdate(_a), Is.False);

            _calls.Clear();
            RunUpdate();
            Assert.That(_calls, Is.EqualTo(new[] { "B", "C" }));
        }

        [Test]
        public void SlowListKeepsItsTurnWhenOneUnsubscribesInItsCallback()
        {
            _a.unsubscribeOnSlowUpdate = true;
            _manager.SubscribeSlowUpdate(_a);
            _manager.SubscribeSlowUpdate(_b);
            _manager.SubscribeSlowUpdate(_c);

            for (var i = 0; i < 4; i++) RunUpdate();
            Assert.That(_calls, Is.EqualTo(new[] { "A", "B", "C", "B" }));
        }

        [Test]
        public void SlowListKeepsItsTurnWhenOneIsUnsubscribedOutsideAPass()
        {
            _manager.SubscribeSlowUpdate(_a);
            _manager.SubscribeSlowUpdate(_b);
            _manager.SubscribeSlowUpdate(_c);

            RunUpdate();
            _manager.UnsubscribeSlowUpdate(_a);
            RunUpdate();
            RunUpdate();
            Assert.That(_calls, Is.EqualTo(new[] { "A", "B", "C" }));
        }

        [Test]
        public void DestroyedSubscribersAreSkippedAndDropped()
        {
            _manager.SubscribeUpdate(_a);
            _manager.SubscribeUpdate(_b);
            _manager.SubscribeSlowUpdate(_a);
            _manager.SubscribeSlowUpdate(_b);
            _manager.SubscribeSlowUpdate(_c);

            RunUpdate();
            Object.DestroyImmediate(_b.gameObject);
            _calls.Clear();
            RunUpdate();
            RunUpdate();
            RunUpdate();
            // Update: A each pass. Slow: B's turn finds it destroyed and drops it, then C, then round to A
            Assert.That(_calls, Is.EqualTo(new[] { "A", "A", "C", "A", "A" }));
            Assert.That(_manager.IsSubscribedUpdate(_a), Is.True);
        }
    }
}
