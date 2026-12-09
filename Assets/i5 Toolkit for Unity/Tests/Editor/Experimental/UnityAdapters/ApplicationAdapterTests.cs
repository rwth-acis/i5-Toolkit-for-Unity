using i5.Toolkit.Core.Experimental.UnityAdapters;
using NUnit.Framework;
using System;

namespace i5.Toolkit.Core.Tests.Experimental
{
    /// <summary>
    /// Smoke tests for the ApplicationAdapter.
    /// Unity's static event cannot be inspected, so these tests only check that subscribing and unsubscribing is safe.
    /// </summary>
    public class ApplicationAdapterTests
    {
        /// <summary>
        /// Checks that adding and removing a handler does not throw
        /// </summary>
        [Test]
        public void DeepLinkActivated_AddAndRemoveHandler_DoesNotThrow()
        {
            ApplicationAdapter adapter = new ApplicationAdapter();
            EventHandler<string> handler = (sender, url) => { };

            Assert.DoesNotThrow(() =>
            {
                adapter.DeepLinkActivated += handler;
                adapter.DeepLinkActivated -= handler;
            });
        }

        /// <summary>
        /// Checks that several handlers can be added and removed again
        /// </summary>
        [Test]
        public void DeepLinkActivated_AddTwiceRemoveTwice_DoesNotThrow()
        {
            ApplicationAdapter adapter = new ApplicationAdapter();
            EventHandler<string> handler1 = (sender, url) => { };
            EventHandler<string> handler2 = (sender, url) => { };

            Assert.DoesNotThrow(() =>
            {
                adapter.DeepLinkActivated += handler1;
                adapter.DeepLinkActivated += handler2;
                adapter.DeepLinkActivated -= handler1;
                adapter.DeepLinkActivated -= handler2;
            });
        }

        /// <summary>
        /// Checks that removing a handler that was never added does not throw
        /// </summary>
        [Test]
        public void DeepLinkActivated_RemoveWithoutAdd_DoesNotThrow()
        {
            ApplicationAdapter adapter = new ApplicationAdapter();
            Assert.DoesNotThrow(() => adapter.DeepLinkActivated -= (sender, url) => { });
        }
    }
}
