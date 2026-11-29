using System.Collections.Generic;
using DerpyNewbie.Common;
using UdonSharp;

namespace DerpyNewbie.Tests.Common
{
    /// <summary>
    /// A subscriber for UpdateManagerTest. It is in the runtime test assembly because Unity can't add a component from
    /// an editor assembly. Outside Udon, <see cref="UdonSharpBehaviour.SendCustomEvent"/> calls these methods directly.
    /// </summary>
    public class UpdateManagerTestSubscriber : UdonSharpBehaviour
    {
        public UpdateManager manager;
        public List<string> calls;
        public int updateCount;

        public bool resubscribeOnUpdate;
        public bool unsubscribeOnUpdate;
        public bool unsubscribeOnSlowUpdate;
        public UdonSharpBehaviour subscribeOnUpdate;

        public void _Update()
        {
            updateCount++;
            calls?.Add(name);
            if (unsubscribeOnUpdate) manager.UnsubscribeUpdate(this);
            if (resubscribeOnUpdate)
            {
                manager.UnsubscribeUpdate(this);
                manager.SubscribeUpdate(this);
            }

            if (subscribeOnUpdate != null) manager.SubscribeUpdate(subscribeOnUpdate);
        }

        public void _SlowUpdate()
        {
            calls?.Add(name);
            if (unsubscribeOnSlowUpdate) manager.UnsubscribeSlowUpdate(this);
        }
    }
}
