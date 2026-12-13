using i5.Toolkit.Core.Experimental.UnityAdapters;
using i5.Toolkit.Core.Utilities;
using i5.Toolkit.Core.VerboseLogging;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Receives the redirect as a deep link (custom URI scheme).
    /// Used on Android, iOS, visionOS and UWP.
    /// It only listens while a session waits for a redirect and never reads the link that started the app.
    /// </summary>
    public class DeepLinkRedirectReceiver : IRedirectReceiver
    {
        /// <summary>
        /// Reference to an application adapter.
        /// In production, this is initialized with an adapter to Unity's Application.
        /// </summary>
        public IApplication ApplicationAPI { get; set; } = new ApplicationAdapter();

        /// <summary>
        /// Starts listening for deep links
        /// </summary>
        /// <param name="appRedirectUri">The redirect URI of the service; deep links must match it</param>
        /// <returns>Returns the session that waits for the redirect</returns>
        /// <exception cref="InvalidOperationException">Thrown if the redirect URI is empty</exception>
        public IRedirectSession StartReceiving(string appRedirectUri)
        {
            if (string.IsNullOrEmpty(appRedirectUri))
            {
                throw new InvalidOperationException("RedirectURI must be set to a custom URI scheme on this platform.");
            }
            return new DeepLinkRedirectSession(ApplicationAPI, appRedirectUri);
        }

        /// <summary>
        /// Checks if a deep link is the redirect to the given redirect URI.
        /// The schemes must be equal and the remaining part (without leading and trailing slashes, query and fragment)
        /// must be equal; case is ignored. Does not throw.
        /// </summary>
        /// <param name="link">The deep link that was received</param>
        /// <param name="appRedirectUri">The configured redirect URI</param>
        /// <returns>Returns true if the link is a redirect to the redirect URI</returns>
        public static bool IsRedirectFor(string link, string appRedirectUri)
        {
            if (!TrySplit(link, out string linkScheme, out string linkRest)
                || !TrySplit(appRedirectUri, out string appScheme, out string appRest))
            {
                return false;
            }
            return string.Equals(linkScheme, appScheme, StringComparison.OrdinalIgnoreCase)
                && string.Equals(linkRest, appRest, StringComparison.OrdinalIgnoreCase);
        }

        private static bool TrySplit(string uri, out string scheme, out string rest)
        {
            scheme = null;
            rest = null;
            if (string.IsNullOrEmpty(uri))
            {
                return false;
            }
            int colon = uri.IndexOf(':');
            if (colon <= 0)
            {
                return false;
            }
            scheme = uri.Substring(0, colon);
            rest = uri.Substring(colon + 1);
            int cut = rest.IndexOfAny(new[] { '?', '#' });
            if (cut >= 0)
            {
                rest = rest.Substring(0, cut);
            }
            rest = rest.TrimStart('/').TrimEnd('/');
            return true;
        }

        /// <summary>
        /// Logs a warning if the app was started by a link that matches the redirect URI.
        /// This usually means that the OS closed the app during the login. The link is not processed.
        /// Does not throw.
        /// </summary>
        /// <param name="appRedirectUri">The configured redirect URI</param>
        public void WarnIfStartedByRedirect(string appRedirectUri)
        {
            try
            {
                if (IsRedirectFor(ApplicationAPI.AbsoluteURL, appRedirectUri))
                {
                    i5Debug.LogWarning("The app was started by a login redirect, probably after the OS closed it during the login. "
                        + "The redirect is ignored. Please start the login again.", this);
                }
            }
            catch (Exception e)
            {
                AppLog.LogTrace("Could not check the start link: " + e.Message, this);
            }
        }

        private class DeepLinkRedirectSession : IRedirectSession
        {
            private readonly IApplication application;
            private readonly TaskCompletionSource<RedirectReceivedEventArgs> completion
                = new TaskCompletionSource<RedirectReceivedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
            private int disposed;
            private int waiting;

            public string RedirectUri { get; }

            public DeepLinkRedirectSession(IApplication application, string redirectUri)
            {
                this.application = application;
                RedirectUri = redirectUri;
                application.DeepLinkActivated += OnDeepLinkActivated;
            }

            public async Task<RedirectReceivedEventArgs> WaitForRedirectAsync(CancellationToken cancellationToken)
            {
                if (Interlocked.Exchange(ref waiting, 1) == 1)
                {
                    throw new InvalidOperationException("The session is already waiting for a redirect.");
                }
                using (cancellationToken.Register(() =>
                {
                    completion.TrySetCanceled(cancellationToken);
                    Dispose();
                }))
                {
                    return await completion.Task;
                }
            }

            private void OnDeepLinkActivated(object sender, string link)
            {
                try
                {
                    if (!IsRedirectFor(link, RedirectUri))
                    {
                        AppLog.LogTrace("Ignoring deep link since it is not the login redirect: " + link, this);
                        return;
                    }
                    int query = link.IndexOf('?');
                    string queryPart = query < 0 ? "" : link.Substring(query);
                    // a fragment is not part of the query
                    int fragment = queryPart.IndexOf('#');
                    if (fragment >= 0)
                    {
                        queryPart = queryPart.Substring(0, fragment);
                    }
                    Dictionary<string, string> parameters = UriUtils.ParseQueryString(queryPart);
                    if (completion.TrySetResult(new RedirectReceivedEventArgs(parameters, RedirectUri)))
                    {
                        Dispose();
                    }
                }
                catch (Exception e)
                {
                    // never throw into Unity's event
                    AppLog.LogTrace("Could not process deep link: " + e.Message, this);
                }
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref disposed, 1) == 1)
                {
                    return;
                }
                application.DeepLinkActivated -= OnDeepLinkActivated;
                // a disposed session that never received a redirect ends its wait as cancelled
                completion.TrySetCanceled();
            }
        }
    }
}
