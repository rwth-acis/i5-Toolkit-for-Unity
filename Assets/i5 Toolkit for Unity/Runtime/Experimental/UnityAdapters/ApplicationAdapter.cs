using System;
using UnityEngine;

namespace i5.Toolkit.Core.Experimental.UnityAdapters
{
    /// <summary>
    /// Adapter for Unity's Application
    /// </summary>
    public class ApplicationAdapter : IApplication
    {
        /// <summary>
        /// Connects to Application.absoluteURL
        /// </summary>
        public string AbsoluteURL => Application.absoluteURL;

        private EventHandler<string> deepLinkActivated;

        /// <summary>
        /// Connects to Application.deepLinkActivated.
        /// The adapter only subscribes to Unity's static event while it has subscribers itself,
        /// so that an unused adapter is not kept alive by the static event.
        /// </summary>
        public event EventHandler<string> DeepLinkActivated
        {
            add
            {
                if (deepLinkActivated == null)
                {
                    Application.deepLinkActivated += OnDeepLinkActivated;
                }
                deepLinkActivated += value;
            }
            remove
            {
                deepLinkActivated -= value;
                if (deepLinkActivated == null)
                {
                    Application.deepLinkActivated -= OnDeepLinkActivated;
                }
            }
        }

        /// <summary>
        /// Called if the <see cref="Application.deepLinkActivated"/> event was raised
        /// </summary>
        /// <param name="obj"></param>
        private void OnDeepLinkActivated(string obj)
        {
            deepLinkActivated?.Invoke(null, obj);
        }
    }
}
