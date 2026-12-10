using System;
using System.Threading;
using System.Threading.Tasks;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// One receive session of an <see cref="IRedirectReceiver"/>; it belongs to one login attempt.
    /// Dispose it to stop receiving, e.g. to stop the server or to unsubscribe from deep links.
    /// Disposing is idempotent and safe before, during and after waiting.
    /// </summary>
    public interface IRedirectSession : IDisposable
    {
        /// <summary>
        /// The redirect URI that has to be sent to the provider.
        /// Loopback receivers: http://127.0.0.1:port/; deep link receivers: the configured redirect URI.
        /// </summary>
        string RedirectUri { get; }

        /// <summary>
        /// Waits for the first matching redirect
        /// </summary>
        /// <param name="cancellationToken">Token to stop waiting</param>
        /// <returns>Returns the received redirect</returns>
        /// <exception cref="OperationCanceledException">Thrown if the token was cancelled or the session was disposed</exception>
        Task<RedirectReceivedEventArgs> WaitForRedirectAsync(CancellationToken cancellationToken);
    }
}
