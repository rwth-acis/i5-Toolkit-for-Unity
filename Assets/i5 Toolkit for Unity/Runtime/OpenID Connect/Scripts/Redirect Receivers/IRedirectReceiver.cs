namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Receives the redirect of the OpenID Connect provider after the user logged in.
    /// Every platform has its own implementation (e.g. a local web server or a deep link).
    /// </summary>
    public interface IRedirectReceiver
    {
        /// <summary>
        /// Starts receiving exactly one redirect.
        /// Throws if receiving cannot be started, e.g. because the port is in use
        /// or because no redirect URI is set for deep links.
        /// </summary>
        /// <param name="appRedirectUri">The redirect URI of the service.
        /// Loopback receivers show it as the final page; deep link receivers require it and match links against it.</param>
        /// <returns>Returns a session that waits for one redirect</returns>
        IRedirectSession StartReceiving(string appRedirectUri);
    }
}
